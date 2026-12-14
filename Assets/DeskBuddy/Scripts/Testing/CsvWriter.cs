using System.Globalization;
using System.IO;
using System.Text;

namespace DeskBuddy.Testing
{
    /// <summary>Tiny CSV writer: a header, then rows; values are written with invariant culture.</summary>
    public class CsvWriter
    {
        readonly string _path;
        readonly StringBuilder _sb = new StringBuilder();

        /// <summary>Start a file with these column names (written on <see cref="Flush"/>).</summary>
        public CsvWriter(string path, params string[] columns)
        {
            _path = path;
            Row((object[])columns);
        }

        /// <summary>The file path.</summary>
        public string Path => _path;

        /// <summary>Add a row.</summary>
        public void Row(params object[] values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) _sb.Append(',');
                _sb.Append(Format(values[i]));
            }
            _sb.Append('\n');
        }

        /// <summary>Write everything so far to disk.</summary>
        public void Flush()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path));
            File.WriteAllText(_path, _sb.ToString());
        }

        static string Format(object v)
        {
            switch (v)
            {
                case null: return "";
                case float f: return float.IsNaN(f) ? "" : f.ToString("0.####", CultureInfo.InvariantCulture);
                case double d: return double.IsNaN(d) ? "" : d.ToString("0.####", CultureInfo.InvariantCulture);
                case bool b: return b ? "1" : "0";
                default:
                    string s = System.Convert.ToString(v, CultureInfo.InvariantCulture);
                    return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
            }
        }
    }
}
