namespace TextMateSharp.Internal.Grammars;

public static class OptionalStandardTokenType
{
    public const int Other = StandardTokenType.Other;
    public const int Comment = StandardTokenType.Comment;
    public const int String = StandardTokenType.String;
    public const int RegEx = StandardTokenType.RegEx;

    /**
    ** Indicates that no token type is set.
    **/
    public const int NotSet = 8;
}