using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Deskloom
{
    static class UI
    {
        public const string Accent="#644CE4", Ink="#1D2034", Muted="#666D85", Soft="#F5F6FA", Edge="#E2E4ED", Purple="#EFECFF", White="#FFFFFF", Red="#BC394F";
        public static SolidColorBrush C(string hex) { return Board.B(hex); }
        public static Thickness M(double l=0,double t=0,double r=0,double b=0) {return new Thickness(l,t,r,b);}
        public static T At<T>(this T element,Grid parent,int row=0,int col=0) where T:FrameworkElement
        {
            System.Windows.Controls.Grid.SetRow(element,row); System.Windows.Controls.Grid.SetColumn(element,col);parent.Children.Add(element);return element;
        }
        public static T Put<T>(this T element,Panel parent,double top=0,double right=0,double left=0,double bottom=0) where T:FrameworkElement
        { element.Margin=M(left,top,right,bottom); parent.Children.Add(element); return element; }
        static GridLength Span(double size) {return size<0 ? new GridLength(-size,GridUnitType.Star):size==0?GridLength.Auto:new GridLength(size);}
        public static Grid Grid(double[] rows=null,double[] cols=null)
        {
            Grid grid=new Grid();
            if(rows!=null)foreach(double r in rows)grid.RowDefinitions.Add(new RowDefinition{Height=Span(r)});
            if(cols!=null)foreach(double c in cols)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=Span(c)});
            return grid;
        }
        public static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};}
        public static TextBlock Text(string text,double size=14,string color=Ink,bool strong=false)
        {
            return new TextBlock{Text=text,FontSize=size,Foreground=C(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }
        public static TextBlock Copy(string text)
        {
            var t=Text(text,13,Muted); t.TextWrapping=TextWrapping.Wrap; t.LineHeight=20;return t;
        }
        public static TextBlock Icon(string code,double size=16,string color=null)
        {
            var t=new TextBlock{Text=code,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size,
                VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.Normal};
            if(color!=null)t.Foreground=C(color);return t;
        }
        public static Border Box(UIElement content,string background=White,double radius=8,string edge=null,double pad=0)
        {
            return new Border{Background=C(background),CornerRadius=new CornerRadius(radius),BorderBrush=edge==null?null:C(edge),
                BorderThickness=new Thickness(edge==null?0:1),Child=content,Padding=new Thickness(pad)};
        }
        public static Border Line(bool vertical=false)
        {
            Border b=new Border{Background=C(Edge)};
            if(vertical){b.Width=1;b.Height=21;b.VerticalAlignment=VerticalAlignment.Center;}
            else b.Height=1;
            return b;
        }
        public static Button Btn(string label,Action action,string icon=null,string kind="",string tip=null,double height=36)
        {
            var b=new Button{Height=height,FontSize=13.5};
            var p=Row();
            if(!String.IsNullOrEmpty(icon)) Icon(icon,label==null?16:15).Put(p,1,label==null?0:8);
            if(label!=null) new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis}.Put(p);
            if(label==null){b.Width=height;b.Padding=new Thickness(0);}
            b.Content=p;
            if(kind=="primary"){b.Background=C(Accent);b.Foreground=Brushes.White;b.Padding=M(17,0,17,0);}
            if(kind=="outline"){b.Background=Brushes.White;b.BorderThickness=new Thickness(1);b.BorderBrush=C("#D9DCE7");}
            if(kind=="active"){b.Background=C(Purple);b.Foreground=C(Accent);}
            if(kind=="muted")b.Foreground=C(Muted);
            if(tip!=null)b.ToolTip=tip;
            AutomationProperties.SetName(b,label??tip??"");
            if(action!=null)b.Click+=delegate{action();};
            return b;
        }
        public static ComboBox Combo(string[] values,int selected,Action<int> action)
        {
            ComboBox c=new ComboBox{FontSize=13.5,ItemsSource=values,SelectedIndex=selected};
            if(action!=null)c.SelectionChanged+=delegate{if(c.SelectedIndex>=0)action(c.SelectedIndex);};
            c.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e){
                if(c.IsDropDownOpen || c.IsKeyboardFocusWithin)return;
                e.Handled=true;
                var parent=c.Parent as UIElement;
                if(parent!=null) parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice,e.Timestamp,e.Delta){ RoutedEvent=UIElement.MouseWheelEvent,Source=c });
            };
            return c;
        }
        public static ScrollViewer Scroll(UIElement element)
        {
            return new ScrollViewer{Content=element,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        }
        public static Image Image(BitmapSource src,double size)
        {
            Image i=new Image{Source=src,Height=size,Width=size,VerticalAlignment=VerticalAlignment.Center};
            RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.HighQuality);return i;
        }
        public static Button Swatch(string color,bool selected,Action action)
        {
            var b=Btn(null,action,null,"",color,29);
            var dot=Box(null,color,15);
            dot.Width=dot.Height=21;
            if(selected)
            {
                var rgb=C(color).Color;
                var check=Icon("\uE73E",11,(rgb.R*.3+rgb.G*.59+rgb.B*.11)>160?Ink:White);
                check.HorizontalAlignment=HorizontalAlignment.Center;
                dot.Child=check;
            }
            b.Content=Box(dot,White,15,selected?Accent:null,2);
            return b;
        }
    }
}
