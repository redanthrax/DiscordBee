namespace MusicBeePlugin;

using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;

public class LayoutHandler
{
  private readonly Regex _layoutElementRegex;

  public LayoutHandler(Regex layoutElementRegex)
  {
    _layoutElementRegex = layoutElementRegex ?? throw new ArgumentNullException(nameof(layoutElementRegex));
  }

  private string Clean(string input, Dictionary<string, string> values, string separators)
  {
    Dictionary<string, string> emptyValues = new Dictionary<string, string>();

    foreach (KeyValuePair<string, string> entry in values)
    {
      if (string.IsNullOrWhiteSpace(entry.Value))
      {
        emptyValues.Add(entry.Key, entry.Value);
      }
    }
    input = Replace(input, emptyValues);
    // remove excess whitespace
    input = Regex.Replace(input, "\\s+", " ");

    if (string.IsNullOrEmpty(separators))
    {
      return input;
    }

    foreach (char sep in separators)
    {
      string escsep = Regex.Escape(sep.ToString());
      // remove double separators
      input = Regex.Replace(input, "[" + escsep + "]{2,}", sep.ToString());
      // remove separator with whitespace in between
      input = Regex.Replace(input, "[" + escsep + "]\\s+[" + escsep + "]", sep.ToString());
      // remove separators and whitespace at the beginning
      input = Regex.Replace(input, "^\\s*[" + escsep + "]*\\s*", "");
      // remove separators and whitespace at the end
      input = Regex.Replace(input, "\\s*[" + escsep + "]+\\s*$", "");
    }

    return input;
  }

  private string Replace(string input, Dictionary<string, string> values)
  {
    return _layoutElementRegex.Replace(input, match =>
    {
      // complete match is group 0 so we need exactly 2 groups to be able to replace correctly
      if (match.Groups.Count != 2)
      {
        return match.Value;
      }

      string key = match.Groups[1].Captures[0].Value;
      if (values.TryGetValue(key, out string value))
      {
        return value ?? "";
      }

      return match.Value;
    });
  }

  public string Render(string layoutStr, Dictionary<string, string> values, string separators)
  {
    return Replace(Clean(layoutStr, values, separators), values);
  }

  public string RenderUrl(string url, Dictionary<string, string> values, char escapeCharacter)
  {
    return _layoutElementRegex.Replace(url, placeholder =>
    {
      return UnEscapeUrl(WebUtility.UrlEncode(Render(placeholder.Value, values, "")), "###", escapeCharacter);
    });
  }

  private string UnEscapeUrl(string url, string trigger, char escChar)
  {
    // The url must start with a trigger string to prevent unescaping where it's not wanted, e.g. artist names etc.
    // Virtual Tags that need to use this feature must start with this string for escaping to work.
    if (!url.StartsWith(WebUtility.UrlEncode(trigger)))
    {
      return url;
    }

    string finalUrl = url.Substring(WebUtility.UrlEncode(trigger).Length);
    string escCharEnc = WebUtility.UrlEncode(escChar.ToString());
    finalUrl = finalUrl.Replace(escCharEnc+escCharEnc, escChar.ToString());
    string[] split = finalUrl.Split(new string[] {escCharEnc}, StringSplitOptions.None);
    for (int i = 0; i < split.Length; i++)
    {
      if (i > 0 && split[i].StartsWith("%"))
      {
        string decoded = WebUtility.UrlDecode(split[i]);
        string firstCharEnc = WebUtility.UrlEncode(decoded[0].ToString());
        split[i] = decoded[0] + split[i].Substring(firstCharEnc.Length);
      }
    }

    return string.Join(null, split);
  }
}
