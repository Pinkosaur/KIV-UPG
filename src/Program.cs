using System;
using System.Windows.Forms;

namespace SP_UPG
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            int scenarioIndex = 0;
            int spacingX = 40;
            int spacingY = 40;

            if (args.Length > 0)
            {
                if (int.TryParse(args[0], out int parsedScenario) && parsedScenario >= 0 && parsedScenario <= 4)
                {
                    scenarioIndex = parsedScenario;
                }
                if (args.Length > 1 && args[1].StartsWith("-g"))
                {
                    var gridArgs = args[1].Substring(2).Split('x');
                    if (gridArgs.Length == 2 &&
                        int.TryParse(gridArgs[0], out int parsedGridX) &&
                        int.TryParse(gridArgs[1], out int parsedGridY) &&
                        parsedGridX > 0 && parsedGridY > 0)
                    {
                        spacingX = parsedGridX;
                        spacingY = parsedGridY;
                    }
                }
            }
            
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(scenarioIndex, spacingX, spacingY));
        }
    }
}
