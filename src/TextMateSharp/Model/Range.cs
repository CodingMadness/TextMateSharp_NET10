namespace TextMateSharp.Model;

public class Range(int fromLineNumber, int toLineNumber)
{
    public int FromLineNumber { get; private set; } = fromLineNumber;
    public int ToLineNumber { get; set; } = toLineNumber;

    public Range(int lineNumber) : this(lineNumber, lineNumber)
    {
    }
}