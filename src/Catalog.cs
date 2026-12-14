using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace Deskloom
{
    static class Classifier
    {
        static bool Any(string text,string terms) { return terms.Split('|').Any(t=>text.Contains(t)); }
        public static string Type(string ext, bool dir)
        {
            if(dir) return "folders";
            switch(ext.ToLowerInvariant())
            {
                case ".lnk": case ".url": case ".exe": case ".appref-ms": case ".msc": case ".bat":
                case ".cmd": case ".msi": case ".appx": case ".ps1": case ".com": case ".website": return "apps";
                case ".png": case ".ico": case ".bmp": case ".heic": case ".avif": case ".gif": case ".jpg": case ".jpeg":
                case ".webp": case ".svg": case ".tif": case ".tiff": case ".psd": case ".ai": case ".raw": return "images";
                case ".mov": case ".avi": case ".mp4": case ".webm": case ".m4v": case ".mkv": case ".flac": case ".mp3":
                case ".wav": case ".m4a": case ".wmv": case ".wma": case ".aac": case ".ogg": return "av";
                case ".txt": case ".xls": case ".xlsx": case ".xlsm": case ".csv": case ".ppt": case ".pptx": case ".doc":
                case ".docx": case ".pdf": case ".rtf": case ".md": case ".one": case ".ods": case ".odt": case ".epub":
                case ".odp": case ".pages": case ".tex": case ".et": case ".wps": case ".caj": return "docs";
                default: return "other";
            }
        }
        public static string Purpose(string label,string ext,string type)
        {
            if(type=="images") return "design";
            if(type=="av") return "media";
            if(type=="docs") return "work";
            string s=label.ToLowerInvariant();
            if(Any(s,"visual studio|vs code|vscode|jetbrains|intellij|pycharm|cursor|android studio|devtools|github|git |docker|postman|sublime|terminal|powershell|putty|python|anaconda|codeblocks|eclipse|unity|notepad++|webstorm|wsl|codex|gitkraken|atom editor|windsurf|trae|jupyter|spyder|rstudio|navicat|vscodium|datagrip|xshell|mobaxterm|xftp|winscp|node.js|arduino|hbuilder|vercel|clion|编程|开发|终端") ||
                ".cs .cpp .py .rs .go .js .ts .html .css .json .java .sql .ipynb .ps1 .sh".Split(' ').Contains(ext)) return "code";
            if(Any(s,"photoshop|illustrator|premiere|lightroom|figma|sketch|adobe xd|indesign|after effects|coreldraw|paint|inkscape|affinity|davinci|blender|autocad|canva|krita|gimp|solidworks|3ds max|cinema 4d|corel|draw.io|snipaste|pixso|capcut|irfanview|faststone|visio|rhino|剪映|美图|画图|绘图|设计|图片|截图|看图|制图|相机")) return "design";
            if(Any(s,"teams|slack|discord|wechat|whatsapp|telegram|zoom|skype|chrome|edge|firefox|safari|opera|browser|brave|outlook|mail|feishu|dingtalk|thunderbird|qq|微信|钉钉|飞书|浏览器|邮箱|会议|通讯") || ext==".url") return "web";
            if(Any(s,"music|video|spotify|player|vlc|netflix|youtube|steam|xbox|epic games|itunes|obs studio|audacity|bilibili|游戏|影音|影视|视频|音乐|播放|娱乐|哔哩")) return "media";
            if(type=="folders" || Any(s,"office|word|excel|powerpoint|onedrive|onenote|notion|obsidian|acrobat|pdf|reader|todo|trello|evernote|calendar|zotero|wps|dropbox|drive|note|chatgpt|claude|matlab|originpro|origin 2|endnote|mendeley|chemdraw|chemoffice|chembio|chem3d|gaussview|gaussian|material studio|materials studio|scifinder|pymol|schrodinger|avogadro|vesta|graphpad|prism|mathcad|mathematica|spss|typora|xmind|foxit|calibre|texstudio|overleaf|deepseek|腾讯文档|文档|办公|笔记|文献|翻译|网盘|日历|有道|阅读|会议纪要|知网|科研|豆包|表格|学术|思维导图")) return "work";
            return "tools";
        }
        // Ignore transparent pixels. Colorful pixels carry more weight than white icon backgrounds.
        public static string Hue(BitmapSource image)
        {
            if(image==null) return "neutral";
            BitmapSource src=image.Format==PixelFormats.Bgra32 ? image : new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
            byte[] data=new byte[src.PixelWidth*src.PixelHeight*4];
            src.CopyPixels(data,src.PixelWidth*4,0);
            double[] bins=new double[5];
            double total=0;
            for(int i=0;i<data.Length;i+=4)
            {
                double a=data[i+3]/255.0;
                if(a<.35) continue;
                total+=a;
                var rgb=System.Drawing.Color.FromArgb(data[i+2],data[i+1],data[i]);
                double chroma=(Math.Max(rgb.R,Math.Max(rgb.G,rgb.B))-Math.Min(rgb.R,Math.Min(rgb.G,rgb.B)))/255.0;
                if(chroma<.12) continue;
                float h=rgb.GetHue();
                int bin=h<16 || h>=342 ? 4 : h<70 ? 2 : h<172 ? 1 : h<254 ? 3 : 0;
                bins[bin]+=a*chroma;
            }
            if(total==0 || bins.Sum()<total*.055) return "neutral";
            return Words.Categories[1][Array.IndexOf(bins,bins.Max())];
        }
    }

    sealed class Catalog
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct FileInfoNative
        {
            public IntPtr Icon;
            public int Index;
            public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Display;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string Type;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SHGetFileInfo(IntPtr pidl,uint attrs,out FileInfoNative info,uint size,uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();

        public List<DesktopItem> Items=new List<DesktopItem>();
        public List<MonitorGrid> Screens=new List<MonitorGrid>();
        public bool AutoArrange, IconsHidden, Snap;
        static BitmapSource ReadIcon(IntPtr pidl)
        {
            FileInfoNative info;
            if(SHGetFileInfo(pidl,0,out info,(uint)Marshal.SizeOf(typeof(FileInfoNative)),0x108)==IntPtr.Zero || info.Icon==IntPtr.Zero) return null;
            try
            {
                BitmapSource source=Imaging.CreateBitmapSourceFromHIcon(info.Icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                source.Freeze(); return source;
            }
            catch { return null; }
            finally { DestroyIcon(info.Icon); }
        }
        public static string Key(string path)
        {
            // A key identifies a desktop entry, never a shortcut target. Omit local paths from exports.
            string name=path;
            foreach(var root in new []{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory})
            {
                string prefix=Environment.GetFolderPath(root).TrimEnd('\\')+"\\";
                if(prefix.Length>1 && path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                { name=(root==Environment.SpecialFolder.DesktopDirectory?"user/":"shared/")+path.Substring(prefix.Length); break; }
            }
            using(var hash=SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(name.ToUpperInvariant()))).Replace("-","");
        }
        static int GridStart(IEnumerable<int> coords, int pitch, int normal)
        {
            var mode=coords.Select(x=>((x%pitch)+pitch)%pitch).GroupBy(x=>x).OrderByDescending(g=>g.Count()).FirstOrDefault();
            if(mode==null || mode.Count()<2) return normal;
            return mode.Key>pitch*.8 ? mode.Key-pitch : mode.Key;
        }
        public static double SystemScale()
        {
            try { return Math.Max(1,GetDpiForSystem()/96.0); } catch { return 1; }
        }
        public static Catalog Read(Shell shell,bool withIcons)
        {
            var result=new Catalog {AutoArrange=shell.AutoArrange,IconsHidden=shell.IconsHidden,Snap=shell.Snap};
            var screens=Forms.Screen.AllScreens.OrderByDescending(s=>s.Primary).ThenBy(s=>s.DeviceName).ToArray();
            double scale=SystemScale();
            int dx=shell.Spacing.X, dy=shell.Spacing.Y;
            if(dx<16 || dy<16) throw new InvalidOperationException("Invalid Explorer grid.");
            int icon=Math.Max(12,Math.Min(dx-4,(int)Math.Round(shell.IconSize*scale)));
            var keys=new HashSet<string>();
            foreach(Entry e in shell.Entries)
            {
                string key=Key(e.Path);
                if(!keys.Add(key)) throw new InvalidOperationException(Words.T("Duplicate desktop identifiers. Refresh before applying.","桌面项目标识重复，请刷新后重试。"));
                int d=Array.IndexOf(screens,Forms.Screen.FromPoint(new System.Drawing.Point(e.Position.X+icon/2,e.Position.Y+icon/2)));
                if(d<0)d=0;
                var item=new DesktopItem{Label=e.Label,Position=e.Position,Key=key,Display=d};
                if(withIcons)
                {
                    string ext="";
                    try { ext=Path.GetExtension(e.Path).ToLowerInvariant(); } catch(ArgumentException) { }
                    item.Ext=ext;
                    item.Type=Classifier.Type(ext,Directory.Exists(e.Path));
                    item.Purpose=Classifier.Purpose(e.Label,ext,item.Type);
                    item.Icon=ReadIcon(e.Pidl);
                    item.Hue=Classifier.Hue(item.Icon);
                }
                result.Items.Add(item);
            }
            for(int i=0; i<screens.Length; i++)
            {
                var w=screens[i].WorkingArea;
                var items=result.Items.Where(k=>k.Display==i && shell.Snap);
                int firstX=GridStart(items.Select(k=>k.Position.X-w.X),dx,(dx-icon)/2);
                int firstY=GridStart(items.Select(k=>k.Position.Y-w.Y),dy,(int)(2*scale));
                if(firstX<0) firstX+=dx;
                if(firstY<0) firstY+=dy;
                result.Screens.Add(new MonitorGrid{Left=w.X,Top=w.Y,Width=w.Width,Height=w.Height,StepX=dx,StepY=dy,
                    FirstX=firstX,FirstY=firstY,Icon=icon,Scale=scale});
            }
            return result;
        }
    }
}
