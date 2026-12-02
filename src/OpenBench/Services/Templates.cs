namespace OpenBench.Services;

// starter code
public static class Templates
{
    public static readonly string[] DefaultGlobalUsings = { "System", "System.Collections.Generic", "System.IO", "System.Linq", "System.Threading.Tasks" };

    public static string ConsoleProgram(string ns) =>
$@"namespace {ns}
{{
    internal static class Program
    {{
        private static void Main(string[] args)
        {{
            Console.WriteLine(""Hello from OpenBench!"");
        }}
    }}
}}
";

    public static string WinFormsProgram(string ns) =>
$@"using System.Windows.Forms;

namespace {ns}
{{
    internal static class Program
    {{
        [STAThread]
        private static void Main()
        {{
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Form {{ Text = ""{ns}"", Width = 800, Height = 600 }});
        }}
    }}
}}
";

    public static string NewClass(string ns, string name) =>
$@"namespace {ns}
{{
    public class {name}
    {{
    }}
}}
";
}
