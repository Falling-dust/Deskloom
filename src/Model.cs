using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Deskloom
{
    static class Words
    {
        public static bool Chinese;
        public static string T(string en, string zh) { return Chinese ? zh : en; }
        public static readonly string[] Modes = {"purpose","color","type","custom"};
        public static readonly string[] Palette = {"#BCA7FF","#71DECA","#FFBC82","#86C6FF","#FF9FBE","#FFDA77","#A1DF87","#E0E5F4"};
        public static readonly string[][] Categories = {
            new [] {"work", "design", "web", "code", "media", "tools"},
            new [] {"purple","green","orange","blue","red","neutral"},
            new [] {"apps","folders","docs","images","av","other"},
            new string[0]
        };
        public static string Title(string key)
        {
            switch (key)
            {
                case "purpose": return T("Purpose","用途");
                case "color": return T("Icon color","图标颜色");
                case "type": return T("File type","文件类型");
                case "custom": return T("Custom","自定义");
                case "work": return T("Productivity","办公效率");
                case "design": return T("Design","设计创作");
                case "web": return T("Web & chat","浏览与通讯");
                case "code": return T("Development","开发编程");
                case "media": return T("Media","影音娱乐");
                case "tools": return T("Tools & more","工具与其他");
                case "purple": return T("Purple & pink","紫色与粉色");
                case "green": return T("Green","绿色");
                case "orange": return T("Orange & yellow","橙色与黄色");
                case "blue": return T("Blue","蓝色");
                case "red": return T("Red","红色");
                case "neutral": return T("Neutral","中性色");
                case "apps": return T("Applications","应用程序");
                case "folders": return T("Folders","文件夹");
                case "docs": return T("Documents","文档");
                case "images": return T("Images","图片");
                case "av": return T("Audio & video","音视频");
                case "other": return T("Other files","其他文件");
                case "manual": return T("New area","新区域");
                default: return T("Unassigned","未分配");
            }
        }
    }

    public class Look
    {
        public string Color = Words.Palette[0], Font = "Segoe UI";
        public int Shape = 0, Line = 0, Width = 2, Fill = 18, Opacity = 95, Size = 18;
        public bool Bold = true, Italic;
        public Look Copy() { return (Look)MemberwiseClone(); }
        public void Validate()
        {
            Require(Color != null && Regex.IsMatch(Color, @"\A#[a-fA-F0-9]{6}\z"));
            Require(Shape >= 0 && Shape < 3 && Line >= 0 && Line < 3);
            Require(Width >= 1 && Width <= 10 && Fill >= 0 && Fill <= 100 && Opacity >= 5 && Opacity <= 100);
            Require(Size >= 10 && Size <= 40 && !String.IsNullOrWhiteSpace(Font) && Font.Length <= 100);
            Require(Font.IndexOfAny(new [] {':','/','\\','#',',','\0'}) == -1 && !Font.Any(Char.IsControl));
        }
        internal static void Require(bool test)
        {
            if (!test) throw new InvalidDataException(Words.T("Invalid or unsupported Deskloom settings.","Deskloom 配置无效或版本不受支持。"));
        }
    }

    public class Area
    {
        public string Id = Guid.NewGuid().ToString("N"), Kind = "manual", Name = "", Match = "";
        public Look Style = new Look();
        // Local fractions survive resizing or importing the area on another display.
        public Mark Tag;
        public List<Mark> Trace;
        public Dictionary<string,Mark> Places;
        public string PurposeRule, ColorRule, TypeRule;
        internal bool Traced {get {return Trace!=null;}}
        internal bool Matches(DesktopItem item)
        {
            return (!String.IsNullOrEmpty(PurposeRule) && PurposeRule==item.Purpose)
                || (!String.IsNullOrEmpty(ColorRule) && ColorRule==item.Hue)
                || (!String.IsNullOrEmpty(TypeRule) && TypeRule==item.Type);
        }
        public double X, Y, W, H;
        public string Title() { return String.IsNullOrWhiteSpace(Name) ? Words.Title(Kind) : Name; }
        public Rect Bounds() { return new Rect(X, Y, W, H); }
        public void Set(Rect r) { X=r.X; Y=r.Y; W=r.Width; H=r.Height; }
        public void Validate(string mode)
        {
            Look.Require(!String.IsNullOrEmpty(Id) && Id.Length <= 64 && (Kind=="manual" || Words.Categories[Array.IndexOf(Words.Modes,mode)].Contains(Kind)));
            Look.Require(Name != null && Name.Length <= 48 && !Name.Any(Char.IsControl) && Match != null && Match.Length <= 512);
            double min=Traced ? .0001 : .015;
            Look.Require(X >= 0 && Y >= 0 && W >= min && H >= min && X+W <= 1.000001 && Y+H <= 1.000001);
            Look.Require(Tag==null || Tag.Valid());
            Look.Require(String.IsNullOrEmpty(PurposeRule) || Words.Categories[0].Contains(PurposeRule));
            Look.Require(String.IsNullOrEmpty(ColorRule) || Words.Categories[1].Contains(ColorRule));
            Look.Require(String.IsNullOrEmpty(TypeRule) || Words.Categories[2].Contains(TypeRule));
            if(Traced)
            {
                Look.Require(Trace.Count>=3 && Trace.Count<=512 && Trace.All(p=>p!=null && p.Valid()));
                Look.Require(Boundaries.Path(Trace, new Rect(0,0,1000,1000)).GetArea()>=1);
            }
            Look.Require(Places==null || (Places.Count<=10000 && Places.All(kv=>kv.Key.Length<=128 && kv.Value!=null && kv.Value.Valid())));
            Look.Require(Style != null);
            Style.Validate();
        }
    }

    public class Layout
    {
        public int Display;
        public string Mode, Preset;
        public string Key() { return String.IsNullOrEmpty(Preset)?Mode:Preset; }
        public List<Area> Areas = new List<Area>();
        public Dictionary<string,string> Pins = new Dictionary<string,string>();
        public bool AutoFit = true;
        public void Validate()
        {
            Look.Require(Display >= 0 && Display <= 64 && Words.Modes.Contains(Mode) && Areas != null && Areas.Count <= 32 && Pins != null && Pins.Count <= 10000);
            HashSet<string> ids = new HashSet<string>();
            foreach (Area a in Areas)
            {
                Look.Require(a!=null && ids.Add(a.Id));
                a.Validate(Mode);
            }
            foreach (var pin in Pins) Look.Require(pin.Key.Length<=128 && (pin.Value=="" || ids.Contains(pin.Value)));
        }
        public static Layout Create(int display, string mode)
        {
            Layout l=new Layout{Display=display,Mode=mode,AutoFit=mode!="custom"};
            int i=0;
            foreach(string category in Words.Categories[Array.IndexOf(Words.Modes,mode)])
                l.Areas.Add(new Area {Kind=category, Style=new Look {Color = Words.Palette[i++]}});
            return l;
        }
        internal Area Assign(DesktopItem item)
        {
            string id;
            if (Pins.TryGetValue(item.Key,out id)) return Areas.FirstOrDefault(a=>a.Id==id);
            Area match=Rule(item);
            if(match!=null)return match;
            string category = Mode=="purpose"?item.Purpose:Mode=="type"?item.Type:Mode=="color"?item.Hue:"";
            return Areas.FirstOrDefault(a=>a.Kind==category);
        }
        internal Area Rule(DesktopItem item)
        {
            foreach (Area a in Areas)
            {
                if (a.Matches(item))return a;
                if (String.IsNullOrWhiteSpace(a.Match)) continue;
                foreach (string rule in a.Match.Split(',', '，', '\n'))
                {
                    string term=rule.Trim();
                    if (term.Length==0) continue;
                    if (term.StartsWith("*.")) term = term.Substring(1);
                    if (term.StartsWith(".") ? item.Ext.Equals(term,StringComparison.OrdinalIgnoreCase)
                        : item.Label.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0) return a;
                }
            }
            return null;
        }
        public void Remove(Area area)
        {
            Areas.Remove(area);
            foreach(string key in Pins.Where(p=>p.Value==area.Id).Select(p=>p.Key).ToArray()) Pins.Remove(key);
        }
        public bool Overlaps()
        {
            for (int i=0;i<Areas.Count;i++)
                foreach (Area b in Areas.Skip(i+1))
                {
                    Area a=Areas[i];
                    Rect r=Rect.Intersect(a.Bounds(), b.Bounds());
                    if (r.Width<=.00001 || r.Height<=.00001)continue;
                    // A lasso cuts its footprint out of rectangular groups.
                    if(a.Traced!=b.Traced)continue;
                    if(!a.Traced || Boundaries.Intersects(a,b)) return true;
                }
            return false;
        }
    }

    public class Preset
    {
        public string Id=Guid.NewGuid().ToString("N"),Name;
    }

    [System.Runtime.Serialization.DataContract]
    public class Preferences
    {
        [System.Runtime.Serialization.DataMember(IsRequired=true)] public int Version = 2;
        [System.Runtime.Serialization.DataMember(IsRequired=true)] public string Language = "en", Mode = "purpose";
        [System.Runtime.Serialization.DataMember(IsRequired=true)] public bool Wallpaper;
        [System.Runtime.Serialization.DataMember(IsRequired=true)] public List<Layout> Layouts = new List<Layout>();
        [System.Runtime.Serialization.DataMember] public List<Preset> Presets=new List<Preset>();
        [System.Runtime.Serialization.DataMember] public int NewFiles;
        [System.Runtime.Serialization.DataMember] public bool GroupAdditions;
        public string[] Keys(){return Words.Modes.Concat(Presets.Select(p=>p.Id)).ToArray();}
        public string Title(string key)
        {
            Preset p=Presets.FirstOrDefault(s=>s.Id==key);
            return p==null?Words.Title(key):p.Name;
        }
        public void Validate()
        {
            Look.Require(Version==1 || Version==2);
            if(Version==1 && Presets==null)Presets=new List<Preset>();
            Version=2;
            Look.Require(Presets!=null && Presets.Count<=128 && NewFiles>=0 && NewFiles<3);
            HashSet<string> names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> ids=new HashSet<string>();
            foreach(Preset p in Presets)
            {
                Guid id;
                Look.Require(p!=null && Guid.TryParseExact(p.Id,"N",out id) && ids.Add(p.Id));
                Look.Require(!String.IsNullOrWhiteSpace(p.Name) && p.Name.Length<=40 && !p.Name.Any(Char.IsControl) && names.Add(p.Name.Trim()));
            }
            Look.Require((Language=="en" || Language=="zh") && Keys().Contains(Mode) && Layouts!=null && Layouts.Count<=8580);
            HashSet<string> seen = new HashSet<string>();
            foreach(Layout layout in Layouts)
            {
                Look.Require(layout!=null && seen.Add(layout.Display+"-"+layout.Key()));
                Look.Require(String.IsNullOrEmpty(layout.Preset) || ids.Contains(layout.Preset));
                layout.Validate();
            }
        }
        internal void CheckName(string name,string except)
        {
            if(String.IsNullOrWhiteSpace(name) || name.Trim().Length>40 || name.Any(Char.IsControl) ||
               Keys().Any(k=>k!=except && Title(k).Equals(name.Trim(),StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException(Words.T("Choose a unique name of up to 40 characters.","请输入不重复的名称，最多 40 个字符。"));
        }
        public void AddPreset(string name,Layout source,int display)
        {
            CheckName(name,null);
            if(Presets.Count>=128)throw new InvalidOperationException(Words.T("Up to 128 group sets are supported.","最多可创建 128 个分组方案。"));
            var preset=new Preset{Name=name.Trim()};
            Layout copy=source==null?Layout.Create(display,"custom"):Store.Copy(source);
            copy.Preset=preset.Id;copy.Display=display;
            Presets.Add(preset);Layouts.Add(copy);Mode=preset.Id;
        }
        public void RemovePreset(string id)
        {
            if(Presets.RemoveAll(p=>p.Id==id)==0)return;
            Layouts.RemoveAll(l=>l.Preset==id);
            if(Mode==id)Mode="custom";
        }
        public Layout Get(int display)
        {
            Layout l=Layouts.FirstOrDefault(p=>p.Display==display && p.Key()==Mode);
            if (l==null)
            {
                bool builtIn=Words.Modes.Contains(Mode);
                l=Layout.Create(display,builtIn?Mode:"custom");
                if(!builtIn) l.Preset=Mode;
                Layouts.Add(l);
            }
            return l;
        }
    }

    static class Store
    {
        public static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Deskloom");
        public static string Settings { get { return Path.Combine(Root,"settings.json"); } }
        public static string Session { get { return Path.Combine(Root,"desktop.json"); } }
        const int Limit = 8*1024*1024;
        static DataContractJsonSerializer Serializer<T>()
        {
            return new DataContractJsonSerializer(typeof(T),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=300000, UseSimpleDictionaryFormat=true});
        }
        public static byte[] Bytes<T>(T value)
        {
            using(MemoryStream stream=new MemoryStream()) { Serializer<T>().WriteObject(stream,value); return stream.ToArray(); }
        }
        public static T Parse<T>(byte[] bytes)
        {
            using(MemoryStream stream=new MemoryStream(bytes)) return (T)Serializer<T>().ReadObject(stream);
        }
        public static T Copy<T>(T value) { return Parse<T>(Bytes(value)); }
        public static T Load<T>(string file)
        {
            using(FileStream stream=File.OpenRead(file))
            {
                Look.Require(stream.Length>0 && stream.Length<=Limit);
                T value=(T)Serializer<T>().ReadObject(stream);
                Look.Require(value!=null);
                return value;
            }
        }
        public static Preferences Read(string file)
        {
            Preferences value=Load<Preferences>(file);
            value.Validate();
            return value;
        }
        public static void Save<T>(string file,T value)
        {
            byte[] bytes=Bytes(value);
            Look.Require(bytes.Length<=Limit);
            string directory=Path.GetDirectoryName(Path.GetFullPath(file));
            Directory.CreateDirectory(directory);
            string temp=Path.Combine(directory,".deskloom-"+Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using (FileStream output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                { output.Write(bytes,0,bytes.Length); output.Flush(true); }
                if (File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    sealed class DesktopItem
    {
        public string Key, Label, Ext, Purpose, Type, Hue;
        public Pixel Position;
        public BitmapSource Icon;
        public int Display;
    }
}
