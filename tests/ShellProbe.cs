using System;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace Deskloom
{
    class ShellProbe
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread] static int Main()
        {
            try
            {
                SetProcessDPIAware();
                Console.WriteLine("Virtual screen " + SystemInformation.VirtualScreen);
                foreach (Screen s in Screen.AllScreens) Console.WriteLine(s.DeviceName+" "+s.WorkingArea);
                using (Shell shell = new Shell())
                {
                    Console.WriteLine("{0} items, {1} unique identifiers, origin {2}, spacing {3}, icon width {4}, auto {5}, snap {6}, hidden {7}",
                        shell.Entries.Count, shell.Entries.Select(e=> e.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count(), shell.Origin,
                        shell.Spacing, shell.IconSize, shell.AutoArrange, shell.Snap, shell.IconsHidden);
                    Console.WriteLine("Example grid points: "+String.Join(" ", shell.Entries.Take(10).Select(e=>e.Position.ToString())));
                    Catalog desktop=Catalog.Read(shell,true);
                    Console.WriteLine("Loaded {0} shell icons",desktop.Items.Count(i=>i.Icon!=null));
                    for(int d=0; d<desktop.Screens.Count; d++)
                    foreach(string mode in Words.Modes)
                    {
                        var l=Layout.Create(d,mode);
                        var p=new Plan(l,desktop.Screens[d],desktop.Items.Where(k=>k.Display==d));
                        Console.WriteLine(mode+" "+String.Join(" ",l.Areas.Select(a=>a.Kind+" "+p.Groups[a].Count+"/"+p.Capacity[a]))+" overflow "+p.Overflow.Count+" unassigned "+p.Unassigned.Count+" conflicts "+p.Overlap);
                    }
                }
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
