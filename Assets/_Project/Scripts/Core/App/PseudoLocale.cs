using System.Text;

namespace Game.Core.App
{
    /// <summary>A stand-in "language" for finding layout faults: letters get accents, the text is about a third
    /// longer, and it is wrapped in brackets so a clipped end shows. Format slots such as {0} are kept.</summary>
    public static class PseudoLocale
    {
        const string Plain = "aeiouyAEIOUYcnCN";
        const string Accented = "àéîõüÿÀÉÎÕÜÝçñÇÑ";

        public static string Convert(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var result = new StringBuilder("[");
            var slot = false;
            foreach (var letter in text)
            {
                if (letter == '{') slot = true;
                var at = slot ? -1 : Plain.IndexOf(letter);
                result.Append(at >= 0 ? Accented[at] : letter);
                if (letter == '}') slot = false;
            }
            var extra = text.Length / 3;
            for (var count = 0; count < extra; count++) result.Append(count % 2 == 0 ? '~' : '·');
            return result.Append(']').ToString();
        }
    }
}
