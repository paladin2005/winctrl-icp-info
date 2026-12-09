local lfs = require('lfs')

package.path = package.path .. ';' .. lfs.currentdir() .. '/LuaSocket/?.lua'
package.cpath = package.cpath .. ';' .. lfs.currentdir() .. '/LuaSocket/?.dll'

local socket = require('socket')

local HOST = '127.0.0.1'
local APP_PORT = 42090
local COMMAND_PORT = 42091
local SEND_INTERVAL = 0.05
local PROBE_CHUNK = 250
local PROBE_STEP = 0.002

local sender
local receiver
local nextSendAt = 0
local args = {}
local lampLists = {}
local params = {}
local ufcParams = {}
local paramHandles = {}
local probeFrom
local probeTo
local probeNext
local probeSent = {}
local savedParamsFor
local lastError
local ded
local dedLayouts = {}
local dedDump
local ufc
local ufcDump
local dumps = false

local DED_ROWS = 5
local DED_COLUMNS = 24
local DED_SEPARATOR = '-----------------------------------------'
local DED_DUMP_LIMIT = 400
local UFC_DUMP_LIMIT = 400

local upstreamStart = LuaExportStart
local upstreamAfterNextFrame = LuaExportAfterNextFrame
local upstreamStop = LuaExportStop

local function report(err)
  local message = tostring(err)
  if message == lastError then return end
  lastError = message
  log.write('ICPINFO', log.ERROR, message)
end

local function callUpstream(upstream, name)
  if not upstream then return end
  local succeeded, err = pcall(upstream)
  if not succeeded then report('Error in the ' .. name .. ' of another export script: ' .. tostring(err)) end
end

local function number(value)
  if type(value) == 'string' then value = tonumber(value) end
  if type(value) == 'number' and value == value and value ~= math.huge and value ~= -math.huge then return value end
  return nil
end

local function add(lines, key, value)
  value = number(value)
  if value then lines[#lines + 1] = key .. ' ' .. string.format('%.4f', value) end
end

local function call(name, ...)
  local f = _G[name]
  if type(f) ~= 'function' then return nil end
  local succeeded, result = pcall(f, ...)
  if succeeded then return result end
  return nil
end

local function cockpitParams()
  if type(list_cockpit_params) ~= 'function' then return nil end
  local succeeded, text = pcall(list_cockpit_params)
  if succeeded and type(text) == 'string' then return text end
  return nil
end

local function saveCockpitParams(aircraft, suffix)
  local text = cockpitParams()
  if not text then return end
  local name = tostring(aircraft):gsub('[^%w%-_]', '_')
  local file = io.open(lfs.writedir() .. 'Logs/IcpInfo-cockpit-params-' .. name .. suffix .. '.txt', 'w')
  if not file then return end
  file:write('-- ', tostring(aircraft), '\n', text)
  file:close()
end

local function readText(path)
  local file = io.open(path, 'r')
  if not file then return nil end
  local text = file:read('*a')
  file:close()
  return text
end

local function loadDedLayout(module)
  local scripts = lfs.currentdir() .. '/Mods/aircraft/' .. module .. '/Cockpit/Scripts/'
  local pagesPath = scripts .. 'Displays/Common/indicator/DED/Pages/'
  local init = readText(scripts .. 'Displays/Common/indicator/DED/DED_Pages_init.lua')
  if not init then return nil, 'no DED pages in ' .. scripts end
  local layout = { names = {}, pages = {}, count = 0, errors = 0 }
  local page
  local function place(name, pos, inverse)
    if type(name) ~= 'string' or type(pos) ~= 'table' then return end
    local col, row = tonumber(pos[1]), tonumber(pos[2])
    if not col or not row then return end
    layout.names[name] = layout.names[name] or {}
    table.insert(layout.names[name], { page = page, col = col, row = row, inverse = inverse })
    layout.pages[page][name] = true
  end
  local env = setmetatable({}, { __index = _G })
  env.LockOn_Options = { script_path = scripts, common_script_path = '' }
  env.addText = function(name, text, pos, inv)
    if type(inv) == 'table' then
      place(name .. '_inv', pos, true)
      place(name, pos, false)
    else
      place(name, pos, inv == true)
    end
  end
  env.addAsteriscs = function(name, pos, length)
    if type(pos) ~= 'table' or type(length) ~= 'number' then return end
    place(name .. '_lhs', pos, true)
    place(name .. '_rhs', { pos[1] + length + 1, pos[2] }, true)
  end
  env.addLocalPlaceholder = function(name) return { name = name } end
  env.addBigOFF = function() end
  local function run(path)
    local chunk = loadfile(path)
    if not chunk then
      layout.errors = layout.errors + 1
      return
    end
    setfenv(chunk, env)
    if not pcall(chunk) then layout.errors = layout.errors + 1 end
  end
  env.dofile = function(path)
    if type(path) == 'string' and path:find('Common/indicator/DED/Pages/', 1, true) then run(path) end
  end
  for relative in init:gmatch('DED_PagesPath%.%."([^"]+)"') do
    page = relative
    layout.pages[page] = layout.pages[page] or {}
    layout.count = layout.count + 1
    run(pagesPath .. relative)
  end
  if layout.count == 0 then return nil, 'no DED pages listed in ' .. scripts end
  return layout
end

local function readIndication(text)
  local items = {}
  local expectName = false
  for line in (text .. '\n'):gmatch('([^\n]*)\n') do
    line = line:gsub('\r$', '')
    if line == DED_SEPARATOR then
      expectName = true
    elseif expectName then
      items[#items + 1] = { name = line }
      expectName = false
    elseif #items > 0 and items[#items].value == nil and line ~= 'children are {' and line ~= '}' then
      items[#items].value = line
    end
  end
  return items
end

local function composeDed(layout, items)
  local present = {}
  for _, item in ipairs(items) do present[item.name] = true end
  local scores = {}
  local function score(page)
    if scores[page] then return scores[page] end
    local total = 0
    for name in pairs(layout.pages[page]) do
      if present[name] then total = total + 1 end
    end
    scores[page] = total
    return total
  end
  local rows, masks = {}, {}
  for row = 0, DED_ROWS - 1 do
    rows[row], masks[row] = {}, {}
    for col = 0, DED_COLUMNS - 1 do
      rows[row][col] = ' '
      masks[row][col] = '0'
    end
  end
  local unknown = {}
  for _, item in ipairs(items) do
    local candidates = layout.names[item.name]
    if not candidates then
      if item.value and item.value ~= '' and item.value ~= 'children are {' then unknown[#unknown + 1] = item.name end
    elseif item.value and item.value ~= '' then
      local best = candidates[1]
      for i = 2, #candidates do
        if score(candidates[i].page) > score(best.page) then best = candidates[i] end
      end
      if best.row >= 0 and best.row < DED_ROWS then
        for i = 1, #item.value do
          local col = best.col + i - 1
          if col >= 0 and col < DED_COLUMNS then
            rows[best.row][col] = item.value:sub(i, i)
            if best.inverse then masks[best.row][col] = '1' end
          end
        end
      end
    end
  end
  local lines = {}
  for row = 0, DED_ROWS - 1 do
    lines[#lines + 1] = 'ded' .. row .. ' ' .. table.concat(rows[row], '', 0, DED_COLUMNS - 1) .. '|' .. table.concat(masks[row], '', 0, DED_COLUMNS - 1)
  end
  return lines, unknown
end

local function dumpDed(aircraft, text, lines, unknown)
  if not dedDump then
    local name = tostring(aircraft):gsub('[^%w%-_]', '_')
    dedDump = { path = lfs.writedir() .. 'Logs/IcpInfo-ded-' .. name .. '.txt', count = 0, pages = {} }
    local file = io.open(dedDump.path, 'w')
    if file then file:close() end
  end
  if dedDump.count >= DED_DUMP_LIMIT then return end
  local names = {}
  for name in text:gmatch(DED_SEPARATOR .. '\n([^\n]*)') do names[#names + 1] = name end
  local key = table.concat(names, '|')
  if dedDump.pages[key] then return end
  dedDump.pages[key] = true
  dedDump.count = dedDump.count + 1
  local file = io.open(dedDump.path, 'a')
  if not file then return end
  file:write('==== ', dedDump.count, '\n')
  for _, line in ipairs(lines) do file:write(line, '\n') end
  if #unknown > 0 then file:write('unknown: ', table.concat(unknown, ', '), '\n') end
  file:write(text, '\n')
  file:close()
end

local function dedLines(aircraft, lines)
  if not ded then return end
  local layout = dedLayouts[ded.module]
  if layout == nil then
    local loaded, err = loadDedLayout(ded.module)
    layout = loaded or false
    dedLayouts[ded.module] = layout
    if loaded then
      log.write('ICPINFO', log.INFO, 'DED layout of ' .. ded.module .. ': ' .. loaded.count .. ' pages, ' .. loaded.errors .. ' errors')
    else
      report('DED layout of ' .. ded.module .. ' not loaded: ' .. tostring(err))
    end
  end
  if not layout then return end
  local succeeded, text = pcall(list_indication, ded.indicator)
  if not succeeded or type(text) ~= 'string' then return end
  if text ~= ded.text then
    ded.text = text
    ded.lines, ded.unknown = composeDed(layout, readIndication(text))
    if dumps then dumpDed(aircraft, text, ded.lines, ded.unknown) end
  end
  for _, line in ipairs(ded.lines) do lines[#lines + 1] = line end
end

local function dumpUfc(aircraft, text, lines)
  if not ufcDump then
    local name = tostring(aircraft):gsub('[^%w%-_]', '_')
    ufcDump = { path = lfs.writedir() .. 'Logs/IcpInfo-ufc-' .. name .. '.txt', count = 0, texts = {} }
    local file = io.open(ufcDump.path, 'w')
    if file then file:close() end
  end
  if ufcDump.count >= UFC_DUMP_LIMIT or ufcDump.texts[text] then return end
  ufcDump.texts[text] = true
  ufcDump.count = ufcDump.count + 1
  local file = io.open(ufcDump.path, 'a')
  if not file then return end
  file:write('==== ', ufcDump.count, '\n')
  for _, line in ipairs(lines) do file:write('[', line, ']\n') end
  file:write(text, '\n')
  file:close()
end

local function ufcLines(aircraft, lines)
  if not ufc then return end
  local succeeded, text = pcall(list_indication, ufc.indicator)
  if not succeeded or type(text) ~= 'string' then return end
  if text ~= ufc.text then
    ufc.text = text
    ufc.lines = { 'ufc' }
    for _, item in ipairs(readIndication(text)) do
      if item.value and item.value ~= '' and not item.value:find('[\r\n]') then ufc.lines[#ufc.lines + 1] = 'ufc ' .. item.name .. ' ' .. item.value end
    end
    if dumps then dumpUfc(aircraft, text, ufc.lines) end
  end
  for _, line in ipairs(ufc.lines) do lines[#lines + 1] = line end
end

local function readCommands(aircraft)
  if not receiver then return end
  while true do
    local data = receiver:receive()
    if not data then return end
    local argList = data:match('^args%s*(.*)$')
    if argList then
      args = {}
      for value in argList:gmatch('%d+') do args[#args + 1] = tonumber(value) end
    end
    local lampKey, lampList = data:match('^lamps%s+(%a+)%s*(.*)$')
    if lampKey then
      local list = {}
      for value in lampList:gmatch('%d+') do list[#list + 1] = tonumber(value) end
      lampLists[lampKey] = list
    end
    local ufcParamList = data:match('^ufcparams%s*(.*)$')
    if ufcParamList then
      ufcParams = {}
      for name in ufcParamList:gmatch('%S+') do ufcParams[#ufcParams + 1] = name end
    end
    local paramList = data:match('^params%s*(.*)$')
    if paramList then
      params = {}
      paramHandles = {}
      for name in paramList:gmatch('%S+') do params[#params + 1] = name end
    end
    local indicator, module = data:match('^ded%s+(%d+)%s+(%S+)')
    if indicator then
      if not ded or ded.indicator ~= tonumber(indicator) or ded.module ~= module then ded = { indicator = tonumber(indicator), module = module } end
    elseif data:match('^ded%s+off') then
      ded = nil
    end
    local ufcIndicator = data:match('^ufc%s+(%d+)')
    if ufcIndicator then
      if not ufc or ufc.indicator ~= tonumber(ufcIndicator) then ufc = { indicator = tonumber(ufcIndicator) } end
    elseif data:match('^ufc%s+off') then
      ufc = nil
    end
    if data:match('^dumps%s+on') then dumps = true end
    local from, to = data:match('^probe%s+(%d+)%s+(%d+)')
    if from then
      probeFrom = tonumber(from)
      probeTo = tonumber(to)
      probeNext = probeFrom
      probeSent = {}
      saveCockpitParams(aircraft, '-discovery')
      log.write('ICPINFO', log.INFO, 'Probing cockpit arguments ' .. from .. ' to ' .. to)
    elseif data:match('^probe%s+off') then
      probeFrom = nil
    end
  end
end

local function readParams(lines)
  local names, seen = {}, {}
  for _, list in ipairs({ params, ufcParams }) do
    for _, name in ipairs(list) do
      if not seen[name] then
        seen[name] = true
        names[#names + 1] = name
      end
    end
  end
  if #names == 0 then return end
  local values = {}
  if type(get_param_handle) == 'function' then
    for _, name in ipairs(names) do
      local handle = paramHandles[name]
      if handle == nil then
        local succeeded, result = pcall(get_param_handle, name)
        handle = succeeded and result or false
        paramHandles[name] = handle
      end
      if handle then
        local succeeded, value = pcall(handle.get, handle)
        value = succeeded and number(value) or nil
        if value then values[#values + 1] = name .. ':' .. string.format('%.4f', value) end
      end
    end
  else
    local text = cockpitParams()
    if not text then return end
    text = '\n' .. text
    for _, name in ipairs(names) do
      local value = number(text:match('\n' .. name:gsub('%p', '%%%0') .. ':([^\n]*)'))
      if value then values[#values + 1] = name .. ':' .. string.format('%.4f', value) end
    end
  end
  if #values > 0 then lines[#lines + 1] = 'params ' .. table.concat(values, ' ') end
end

local function probe(device, lines)
  if not probeFrom or not device then return end
  lines[#lines + 1] = 'probing 1'
  local values = {}
  for _ = 1, PROBE_CHUNK do
    local arg = probeNext
    local succeeded, value = pcall(device.get_argument_value, device, arg)
    if succeeded and type(value) == 'number' then
      local last = probeSent[arg]
      if last == nil and value == 0 then
        probeSent[arg] = 0
      elseif last == nil or math.abs(value - last) > PROBE_STEP then
        probeSent[arg] = value
        values[#values + 1] = arg .. ':' .. string.format('%.4f', value)
      end
    end
    probeNext = probeNext + 1
    if probeNext > probeTo then probeNext = probeFrom end
  end
  if #values > 0 then lines[#lines + 1] = 'probe ' .. table.concat(values, ' ') end
end

local routeTick = 0

local function state(self)
  local lines = { 'icpinfo 1', 'aircraft ' .. tostring(self.Name) }
  add(lines, 'seat', call('LoGetPlayerSeat'))
  add(lines, 'ias', call('LoGetIndicatedAirSpeed'))
  add(lines, 'tas', call('LoGetTrueAirSpeed'))
  local velocity = call('LoGetVectorVelocity')
  if velocity and velocity.x and velocity.z then add(lines, 'gs', math.sqrt(velocity.x * velocity.x + velocity.z * velocity.z)) end
  add(lines, 'mach', call('LoGetMachNumber'))
  add(lines, 'alt', call('LoGetAltitudeAboveSeaLevel'))
  add(lines, 'agl', call('LoGetAltitudeAboveGroundLevel'))
  add(lines, 'ralt', call('LoGetRadarAltimeter'))
  add(lines, 'vs', call('LoGetVerticalVelocity'))
  add(lines, 'hdg', call('LoGetMagneticYaw'))
  add(lines, 'thdg', self.Heading)
  if type(self.LatLongAlt) == 'table' then
    local latitude, longitude = number(self.LatLongAlt.Lat), number(self.LatLongAlt.Long)
    if latitude and longitude then
      lines[#lines + 1] = 'lat ' .. string.format('%.6f', latitude)
      lines[#lines + 1] = 'lon ' .. string.format('%.6f', longitude)
    end
  end
  local acceleration = call('LoGetAccelerationUnits')
  if acceleration then add(lines, 'g', acceleration.y) end
  add(lines, 'aoa', call('LoGetAngleOfAttack'))
  local engine = call('LoGetEngineInfo')
  if engine then
    if engine.fuel_internal then
      add(lines, 'fuel', engine.fuel_internal + (engine.fuel_external or 0))
      add(lines, 'fuelint', engine.fuel_internal)
    end
    if engine.RPM then
      add(lines, 'rpm1', engine.RPM.left)
      add(lines, 'rpm2', engine.RPM.right)
    end
  end
  local mcp = call('LoGetMCPState')
  if type(mcp) == 'table' then add(lines, 'mcpwarn', mcp.MasterWarning and 1 or 0) end
  local mech = call('LoGetMechInfo')
  if mech then
    if mech.gear then add(lines, 'gear', mech.gear.value) end
    if mech.flaps then add(lines, 'flaps', mech.flaps.value) end
    if mech.hook then add(lines, 'hook', mech.hook.value) end
    if mech.speedbrakes then add(lines, 'speedbrake', mech.speedbrakes.value) end
    if mech.wheelbrakes then
      add(lines, 'wbrake', mech.wheelbrakes.value)
      add(lines, 'wbrakestatus', mech.wheelbrakes.status)
    end
  end
  local start = call('LoGetMissionStartTime')
  local now = call('LoGetModelTime')
  if start and now then add(lines, 'clock', start + now) end
  routeTick = routeTick + 1
  if routeTick % 200 == 1 then
    local objects = call('LoGetWorldObjects', 'airdromes')
    local entries = {}
    local own = type(self.LatLongAlt) == 'table' and self.LatLongAlt or {}
    local ownLatitude, ownLongitude = number(own.Lat), number(own.Long)
    if type(objects) == 'table' and ownLatitude and ownLongitude then
      local widen = math.cos(math.rad(ownLatitude))
      for _, object in pairs(objects) do
        local geo = type(object) == 'table' and object.LatLongAlt
        local near = type(geo) == 'table' and number(geo.Lat) and number(geo.Long)
          and math.abs(geo.Lat - ownLatitude) < 2.25 and math.abs(geo.Long - ownLongitude) * widen < 2.25
        if near and #entries < 250 then
          local name = (tostring(object.Name or ''):gsub('[|;%c]', ' '))
          entries[#entries + 1] = string.format('%.5f|%.5f|%.1f|%s', geo.Lat, geo.Long, math.deg(number(object.Heading) or 0), name)
        end
      end
      if #entries > 0 then lines[#lines + 1] = 'airdromes ' .. table.concat(entries, ';') end
    end
    add(lines, 'airdromecount', type(objects) == 'table' and #entries or -1)
  end
  if routeTick % 40 == 1 then
    local route = call('LoGetRoute')
    add(lines, 'routepoints', type(_G.LoGetRoute) ~= 'function' and -2 or type(route) ~= 'table' and -1 or type(route.route) ~= 'table' and -3 or #route.route)
    if type(route) == 'table' and type(route.route) == 'table' then
      local points = {}
      for index, point in ipairs(route.route) do
        local world = type(point) == 'table' and point.world_point
        if index <= 60 and type(world) == 'table' then
          local convert = _G.LoLoCoordinatesToGeoCoordinates
          if type(convert) == 'function' then
            local succeeded, first, second = pcall(convert, world.x, world.z)
            if succeeded and type(first) == 'table' then first, second = first.latitude, first.longitude end
            if succeeded and number(first) and number(second) then
              points[#points + 1] = string.format('%.5f,%.5f', first, second)
            end
          end
        end
      end
      if #points > 0 then lines[#lines + 1] = 'route ' .. table.concat(points, ' ') end
      if type(route.goto_point) == 'table' then add(lines, 'goto', route.goto_point.this_point_num) end
    end
  end
  if type(get_param_handle) == 'function' then lines[#lines + 1] = 'paramhandles 1' end

  readParams(lines)
  dedLines(self.Name, lines)
  ufcLines(self.Name, lines)
  local device = GetDevice and GetDevice(0)
  probe(device, lines)
  if #args > 0 and device then
    local values = {}
    for _, arg in ipairs(args) do
      local succeeded, value = pcall(device.get_argument_value, device, arg)
      if succeeded and type(value) == 'number' then values[#values + 1] = arg .. ':' .. string.format('%.4f', value) end
    end
    lines[#lines + 1] = 'args ' .. table.concat(values, ' ')
  end
  local lampArgs, seen = {}, {}
  for _, list in pairs(lampLists) do
    for _, arg in ipairs(list) do
      if not seen[arg] then
        seen[arg] = true
        lampArgs[#lampArgs + 1] = arg
      end
    end
  end
  if #lampArgs > 0 and device then
    local values = {}
    for _, arg in ipairs(lampArgs) do
      local succeeded, value = pcall(device.get_argument_value, device, arg)
      if succeeded and type(value) == 'number' then values[#values + 1] = arg .. ':' .. string.format('%.4f', value) end
    end
    lines[#lines + 1] = 'lamps ' .. table.concat(values, ' ')
  end

  return table.concat(lines, '\n')
end

local function send(text)
  if not sender then return end
  local succeeded, err = pcall(sender.send, sender, text)
  if not succeeded then report(err) end
end

function LuaExportStart()
  callUpstream(upstreamStart, 'LuaExportStart')
  local succeeded, err = pcall(function()
    sender = socket.udp()
    sender:settimeout(0)
    sender:setpeername(HOST, APP_PORT)
    receiver = socket.udp()
    receiver:settimeout(0)
    if not receiver:setsockname(HOST, COMMAND_PORT) then
      receiver:close()
      receiver = nil
    end
  end)
  if not succeeded then report(err) end
  args = {}
  lampLists = {}
  params = {}
  ufcParams = {}
  paramHandles = {}
  probeFrom = nil
  savedParamsFor = nil
  ded = nil
  dedDump = nil
  ufc = nil
  ufcDump = nil
  dumps = false
  nextSendAt = 0
  log.write('ICPINFO', log.INFO, 'ICP Info export started; get_param_handle ' .. (type(get_param_handle) == 'function' and 'available' or 'not available'))
end

function LuaExportAfterNextFrame()
  callUpstream(upstreamAfterNextFrame, 'LuaExportAfterNextFrame')
  local now = socket.gettime()
  if now < nextSendAt then return end
  nextSendAt = now + SEND_INTERVAL
  local succeeded, err = pcall(function()
    local self = call('LoGetSelfData')
    local aircraft = self and self.Name
    readCommands(aircraft)
    if not aircraft then
      send('icpinfo 1\nidle')
      return
    end
    if dumps and savedParamsFor ~= aircraft then
      savedParamsFor = aircraft
      saveCockpitParams(aircraft, '')
    end
    send(state(self))
  end)
  if not succeeded then report(err) end
end

function LuaExportStop()
  callUpstream(upstreamStop, 'LuaExportStop')
  pcall(function()
    send('icpinfo 1\nstop')
    if sender then sender:close() end
    if receiver then receiver:close() end
  end)
  sender = nil
  receiver = nil
end
