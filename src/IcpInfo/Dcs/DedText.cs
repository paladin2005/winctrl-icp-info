namespace IcpInfo;

internal sealed record DedText(string[] Rows, string[] Inverse)
{
  public const int RowCount = 5;
  public const int Columns = 24;

  public bool IsInverse(int row, int column) => Inverse[row][column] == '1';

  public static string[] Blank(char fill = ' ') => [.. Enumerable.Repeat(new string(fill, Columns), RowCount)];

  public static bool TryReadRow(string line, out int row, out string text, out string inverse)
  {
    row = 0;
    text = inverse = "";
    if (line.Length != 6 + Columns * 2 || !line.StartsWith("ded", StringComparison.Ordinal) || line[4] != ' ' || line[5 + Columns] != '|') return false;
    row = line[3] - '0';
    if (row is < 0 or >= RowCount) return false;
    text = line.Substring(5, Columns);
    inverse = line.Substring(6 + Columns, Columns);
    return true;
  }
}
