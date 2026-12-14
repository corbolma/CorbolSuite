// Versione di CorbolSuite. Cambiala qui prima di una nuova distribuzione.
using System.Reflection;

[assembly: AssemblyProduct("CorbolSuite")]
[assembly: AssemblyCopyright(CorbolSuite.AppVersion.Copyright)]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]

namespace CorbolSuite
{
    static class AppVersion
    {
        public const string Author = "Mauro Corboli";
        public const string Copyright = "Copyright © 2026 " + Author + " - MIT License";
        public const string RepoUrl = "https://github.com/corbolma/CorbolSuite";
        public const string Text = "0.3.0";
    }
}
