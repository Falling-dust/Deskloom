using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using U=Deskloom.UI;

namespace Deskloom
{
    sealed partial class Editor
    {
        TextBox nameBox;
        static readonly int[] sizes={10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40};
        static string[] fonts;
        static TextBlock Label(string s){return U.Text(s,13,"#42485F",true);}
        void SetStyle(Action change,bool rebuild=false)
        {
            Before();change();Relayout();Schedule();
            if(rebuild){Inspector();UpdateInfo();}
        }
        void Inspector()
        {
            capacityText=null;nameBox=null;
            var p=new StackPanel{Margin=U.M(compact?16:21,22,compact?16:21,20)};
            panel.Child=U.Scroll(p);
            if(selected==null)
            {
                U.Text(T("Create an area","创建区域"),20,U.Ink,true).Put(p);
                U.Copy(T("Draw around a group of desktop icons. The enclosed icons will be assigned to your new area. Drag more icons into it, or add a rule.",
                    "在桌面上框选图标，框内的图标会分配到新区域。您可以继续拖入更多图标，或添加规则。")).Put(p,14);
                U.Btn(T("Draw area","绘制区域"),()=>Draw(true),"\uE710","primary").Put(p,20);
                ReplaceLassoIcon(U.Btn(T("Lasso","自由圈选"),()=>Draw(true,true),"\uE7A5","outline").Put(p,9));
                U.Btn(T("Draw on desktop","在桌面绘制"),FullDraw,"\uE740","outline").Put(p,9);
                return;
            }
            Area a=selected;
            var top=U.Grid(null,new double[]{-1,0}).Put(p);
            var titles=new StackPanel().At(top);
            U.Text(T("Edit area","编辑区域"),20,U.Ink,true).Put(titles);
            capacityText=U.Text("",12.5,U.Muted).Put(titles,3);
            U.Btn(null,delegate
            {
                if(!Confirm(T("Remove this area from the preview? Its icons stay on the desktop.","从预览中移除此区域？图标将保留在桌面上。")))return;
                Before();layout.Remove(a);selected=null;Rebuild();Schedule();
            },"\uE74D","muted",T("Remove area","移除区域")).At(top,0,1);
            Label(T("Area name","区域名称")).Put(p,19);
            nameBox=new TextBox{Text=a.Title(),MaxLength=48}.Put(p,6);
            bool typing=false;
            nameBox.TextChanged+=delegate
            {
                if(!typing){Before();typing=true;}
                a.Name=nameBox.Text;
                board.InvalidateVisual();Schedule();
            };
            nameBox.LostKeyboardFocus+=delegate{typing=false; if(String.IsNullOrWhiteSpace(nameBox.Text)) nameBox.Text=a.Title();};
            var tabs=U.Grid(null,new double[]{-1,-1}).Put(p,13);
            for(int i=0;i<2;i++)
            {
                bool target=i==1, active=rules==target;
                var tab=U.Btn(target?T("Rules","归类规则"):T("Appearance","外观"),delegate{rules=target;Inspector();UpdateInfo();},null,"",null,37);
                tab.Foreground=U.C(active?U.Accent:U.Muted);
                var line=U.Box(tab,U.White,0,active?U.Accent:U.Edge).At(tabs,0,i);
                line.BorderThickness=U.M(0,0,0,active?2:1);
            }
            if(rules) RulePanel(p,a);else StylePanel(p,a.Style);
        }
        void RuleField(StackPanel p,string label,string[] choices,string current,Action<string> change)
        {
            var row=U.Grid(null,new double[]{-1,154}).Put(p,9);
            U.Text(label,12.5,U.Muted).At(row);
            var labels=new[]{T("None","无")}.Concat(choices.Select(Words.Title)).ToArray();
            U.Combo(labels,Array.IndexOf(choices,current)+1,i=>SetStyle(()=>change(i==0?null:choices[i-1]))).At(row,0,1);
        }
        void RulePanel(StackPanel p,Area a)
        {
            Label(T("Automatic match","自动匹配")).Put(p,20);
            U.Copy(a.Kind=="manual"?T("This is a custom area. Pin items or enter a rule below.","这是自定义区域。请固定项目或在下方输入规则。"):
                Words.Title(layout.Mode)+"  ·  "+Words.Title(a.Kind)).Put(p,6);
            RuleField(p,T("Purpose","用途"),Words.Categories[0],a.PurposeRule,v=>a.PurposeRule=v);
            RuleField(p,T("Icon color","图标颜色"),Words.Categories[1],a.ColorRule,v=>a.ColorRule=v);
            RuleField(p,T("File type","文件类型"),Words.Categories[2],a.TypeRule,v=>a.TypeRule=v);
            Label(T("Names and file extensions","名称与文件扩展名")).Put(p,19);
            var box=new TextBox{MinHeight=72,Text=a.Match,TextWrapping=TextWrapping.Wrap,MaxLength=512,
                VerticalContentAlignment=VerticalAlignment.Top,AcceptsReturn=true}.Put(p,7);
            bool editing=false;
            box.TextChanged+=delegate
            {
                if(!editing){Before();editing=true;}
                a.Match=box.Text;Relayout();Schedule();
            };
            box.LostKeyboardFocus+=delegate{editing=false;};
            U.Copy(T("Match any selected category or any name or extension, e.g. .pdf, report. Pins come first, then the first matching area.",
                "匹配任一选中分类、名称或扩展名，例如 .pdf, 报告。固定项目优先，然后使用首个匹配的区域。")).Put(p,7);
            U.Line().Put(p,21);
            int n=layout.Pins.Values.Count(v=>v==a.Id);
            Label(T("Pinned items","已固定项目")+"  ·  "+n).Put(p,18);
            U.Copy(T("Drag icons into this area or use the Items list to change assignments.","将图标拖到此区域，或在“桌面项目”中更改分配。")).Put(p,6);
            U.Btn(T("Manage items","管理项目"),()=>Navigate(1),"\uE8FD","outline").Put(p,13);
            U.Btn(T("Release all pins in this area","取消此区域全部固定"),delegate
            {
                Before();
                foreach (var k in layout.Pins.Where(k=>k.Value==a.Id).Select(k=>k.Key).ToList())layout.Pins.Remove(k);
                Rebuild();Schedule();
            },null,"muted").Put(p,6).IsEnabled=n>0;
        }
        void SliderRow(StackPanel p,string name,int value,int min,int max,string suffix,Action<int> update)
        {
            var grid=U.Grid(null,new double[]{compact?92:102,-1,44}).Put(p,11);
            U.Text(name,13,"#41475C").At(grid);
            var display=U.Text(value+suffix,12.5,U.Ink,true).At(grid,0,2);
            display.HorizontalAlignment=HorizontalAlignment.Right;
            var slider=new Slider{Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true,TickFrequency=1,SmallChange=1,LargeChange=Math.Max(1,(max-min)/10)}.At(grid,0,1);
            System.Windows.Automation.AutomationProperties.SetName(slider,name);
            bool sliding=false;
            slider.PreviewMouseLeftButtonDown+=delegate{Before();sliding=true;};
            slider.LostMouseCapture+=delegate{sliding=false;};
            slider.ValueChanged+=delegate
            {
                if(!sliding)Before();
                int n=(int)Math.Round(slider.Value);update(n);display.Text=n+suffix;
                board.InvalidateVisual();Schedule();
            };
        }
        void StylePanel(StackPanel p,Look style)
        {
            if(selected.Traced)
            {
                Label(T("Freehand boundary","自由边界")).Put(p,17);
                U.Copy(T("Drag the tag along the outline. Right-click it to reset.","沿轮廓拖动标签，右击标签即可重置。")).Put(p,5);
            }
            else
            {
            Label(T("Shape","形状")).Put(p,17);
            var shapes=U.Grid(null,new double[]{-1,-1,-1}).Put(p,7);
            string[] names={T("Rounded","圆角"),T("Square","直角"),T("Cut","切角")};
            for(int i=0;i<3;i++)
            {
                int index=i;
                bool active=style.Shape==i;
                var b=U.Btn(null,()=>SetStyle(()=>style.Shape=index,true),null,"",names[i],37).At(shapes,0,i);
                b.Width=Double.NaN;b.BorderThickness=new Thickness(1);
                b.BorderBrush=U.C(active?U.Accent:U.Edge);
                b.Foreground=U.C(active?U.Accent:U.Muted);
                b.Background=U.C(active?"#F4F1FF":U.White);b.Margin=U.M(i==0?0:3,0,i==2?0:3);
                var row=U.Row();
                new System.Windows.Shapes.Path{Data=Board.Shape(new Rect(1,1,17,13),i,4.5),Stroke=b.Foreground,StrokeThickness=1.5,
                    VerticalAlignment=VerticalAlignment.Center}.Put(row,1,5);
                U.Text(names[i],12,active?U.Accent:U.Muted,true).Put(row);
                b.Content=row;
            }
            }
            Label(T("Area color","区域颜色")).Put(p,18);
            var swatches=new UniformGrid{Rows=1,Columns=8}.Put(p,7);
            bool custom=!Words.Palette.Take(7).Contains(style.Color);
            foreach(string hex in Words.Palette.Take(7)) U.Swatch(hex,style.Color==hex,()=>SetStyle(()=>style.Color=hex,true)).Put(swatches);
            var more=U.Swatch(custom?style.Color:"#FFFFFF",custom,delegate
            {
                using(var chooser=new Forms.ColorDialog{Color=System.Drawing.ColorTranslator.FromHtml(style.Color),FullOpen=true})
                    if(chooser.ShowDialog()==Forms.DialogResult.OK) SetStyle(()=>style.Color=String.Format("#{0:X2}{1:X2}{2:X2}",chooser.Color.R,chooser.Color.G,chooser.Color.B),true);
            }).Put(swatches);
            more.ToolTip=T("Custom color","自定义颜色");
            if(!custom) more.Content=U.Box(U.Icon("\uE710",13,U.Muted),U.White,13,U.Edge,5);
            var stroke=U.Grid(null,new double[]{-1,135}).Put(p,16);
            Label(T("Border style","边框样式")).At(stroke);
            U.Combo(new[]{T("Solid","实线"),T("Dashed","虚线"),T("Dotted","点线")},style.Line,i=>SetStyle(()=>style.Line=i)).At(stroke,0,1);
            SliderRow(p,T("Line width","线条粗细"),style.Width,1,10," px",v=>style.Width=v);
            SliderRow(p,T("Line opacity","线条不透明度"),style.Opacity,5,100,"%",v=>style.Opacity=v);
            SliderRow(p,T("Fill opacity","填充不透明度"),style.Fill,0,100,"%",v=>style.Fill=v);
            U.Line().Put(p,19);
            Label(T("Label font","标签字体")).Put(p,16);
            if(fonts==null)fonts=Fonts.SystemFontFamilies.Select(f=>f.Source).Where(f=>f.Length<=100 && f.IndexOfAny(new[]{':','/','\\','#',','})<0).OrderBy(f=>f).ToArray();
            var namesList=new[]{style.Font}.Concat(fonts.Where(f=>f!=style.Font)).ToArray();
            U.Combo(namesList,0,i=>SetStyle(()=>style.Font=namesList[i])).Put(p,7);
            var font=U.Grid(null,new double[]{-1,9,43,7,43}).Put(p,8);
            U.Combo(sizes.Select(n=>n+" px").ToArray(),Array.IndexOf(sizes,style.Size),i=>SetStyle(()=>style.Size=sizes[i])).At(font);
            var bold=U.Btn("B",()=>SetStyle(()=>style.Bold=!style.Bold,true),null,style.Bold?"active":"outline",T("Bold","粗体"),35).At(font,0,2);
            bold.FontWeight=FontWeights.Bold;bold.FontSize=16;
            var italic=U.Btn("I",()=>SetStyle(()=>style.Italic=!style.Italic,true),null,style.Italic?"active":"outline",T("Italic","斜体"),35).At(font,0,4);
            italic.FontStyle=FontStyles.Italic;italic.FontFamily=new FontFamily("Georgia");italic.FontSize=16;
            U.Btn(T("Copy style to all areas","复制样式到所有区域"),delegate
            {
                SetStyle(()=>{foreach(var a in layout.Areas) if(a!=selected){var color=a.Style.Color;a.Style=style.Copy();a.Style.Color=color;}});
                Notify(T("Style copied. Each area's color is unchanged.","已复制样式，各区域颜色保持不变。"));
            },"\uE8C8","outline").Put(p,18);
        }
    }
}
