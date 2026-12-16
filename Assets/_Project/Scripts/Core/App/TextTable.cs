using System.Collections.Generic;
using System.Text;
using Game.Core.Common;

namespace Game.Core.App
{
    /// <summary>Every text the player reads, from a table of "key,text" lines. A key with no text
    /// is shown as itself and reported once.</summary>
    public sealed class TextTable : Game.Core.Ports.ITextSource
    {
        readonly Dictionary<string, string> _texts = new Dictionary<string, string>();
        readonly HashSet<string> _missing = new HashSet<string>();
        readonly ILog _log;

        public TextTable(string csv, ILog log)
        {
            _log = log;
            var fields = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            for (var index = 0; index <= csv.Length; index++)
            {
                var letter = index < csv.Length ? csv[index] : '\n';
                if (quoted)
                {
                    if (letter != '"') field.Append(letter);
                    else if (index + 1 < csv.Length && csv[index + 1] == '"') { field.Append('"'); index++; }
                    else quoted = false;
                }
                else if (letter == '"') quoted = true;
                else if (letter == ',') { fields.Add(field.ToString()); field.Clear(); }
                else if (letter == '\n')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                    if (fields.Count >= 2 && fields[0] != "keys") _texts[fields[0]] = fields[1];
                    fields.Clear();
                }
                else if (letter != '\r') field.Append(letter);
            }
        }

        /// <summary>Set by a development tool to look at layouts with longer, accented text; never set in release.</summary>
        public System.Func<string, string> Decorate;

        public string Text(string key)
        {
            if (_texts.TryGetValue(key, out var text)) return Decorate != null ? Decorate(text) : text;
            if (_missing.Add(key)) _log.Write(LogCategory.UI, LogLevel.Warning, "No text for " + key);
            return key;
        }

        public string Text(string key, params object[] args)
        {
            var text = Text(key);
            if (args == null || args.Length == 0) return text;
            try { return string.Format(System.Globalization.CultureInfo.InvariantCulture, text, args); }
            catch (System.FormatException)
            {
                _log.Write(LogCategory.UI, LogLevel.Warning, "Text " + key + " does not fit its arguments");
                return text;
            }
        }
    }
}
