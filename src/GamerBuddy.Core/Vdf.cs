namespace GamerBuddy.Core;

/// <summary>Reads Valve's text format (libraryfolders.vdf, localconfig.vdf). Keys are not case sensitive.</summary>
public static class Vdf
{
    public static Dictionary<string, object> Parse(string text)
    {
        var i = 0;
        return Block(text, ref i);
    }

    private static (string? Text, bool Quoted) Token(string s, ref int i)
    {
        while (i < s.Length)
        {
            if (char.IsWhiteSpace(s[i])) i++;
            else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; }
            else break;
        }
        if (i >= s.Length) return (null, false);
        if (s[i] is '{' or '}') return (s[i++].ToString(), false);
        if (s[i] != '"')
        {
            var start = i;
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] is not ('{' or '}')) i++;
            return (s[start..i], false);
        }
        i++;
        var sb = new System.Text.StringBuilder();
        while (i < s.Length && s[i] != '"')
        {
            if (s[i] == '\\' && i + 1 < s.Length) { i++; sb.Append(s[i] switch { 'n' => '\n', 't' => '\t', var c => c }); }
            else sb.Append(s[i]);
            i++;
        }
        i++;
        return (sb.ToString(), true);
    }

    private static Dictionary<string, object> Block(string s, ref int i)
    {
        var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            var (key, quoted) = Token(s, ref i);
            if (key == null) return d;
            if (!quoted && key == "}") return d;
            if (!quoted && key == "{") continue;
            var (value, valueQuoted) = Token(s, ref i);
            if (value == null) return d;
            if (!valueQuoted && value == "{") d[key] = Block(s, ref i);
            else if (!valueQuoted && value == "}") return d;
            else d[key] = value;
        }
    }

    /// <summary>Follows a path like "Software/Valve/Steam/apps". Null when a step is missing.</summary>
    public static Dictionary<string, object>? Dig(Dictionary<string, object> root, string path)
    {
        var cur = root;
        foreach (var part in path.Split('/'))
        {
            if (!cur.TryGetValue(part, out var next) || next is not Dictionary<string, object> dict) return null;
            cur = dict;
        }
        return cur;
    }
}
