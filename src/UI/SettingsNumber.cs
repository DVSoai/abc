using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

partial class StudioClone {
    sealed class SettingsNumber : Panel {
        readonly TextBox input;
        readonly Label units;
        readonly WorkspaceButton increase,decrease;
        readonly bool hasUnit;
        readonly int min,max,step;
        readonly string zeroText;
        int current;
        internal event EventHandler ValueChanged;

        internal SettingsNumber(string label,int minimum,int maximum,int increment,int initial,string unit,string zeroLabel="") {
            min=minimum;max=maximum;step=increment;current=initial;
            zeroText=zeroLabel;
            AccessibleName=label;
            Height=38;MinimumSize=new Size(0,38);Margin=Padding.Empty;
            BackColor=SettingsField;hasUnit=unit.Length!=0;
            SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            input=SettingsInput(label,DisplayValue(),false);
            input.TextChanged+=delegate{
                int next;
                if(int.TryParse(input.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out next)&&next>=min&&next<=max)
                    Set(next,false);
            };
            input.Leave+=delegate{
                int next;
                Value=int.TryParse(input.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out next)?next:current;
                Invalidate();
            };
            input.GotFocus+=delegate{Invalidate();};
            input.KeyDown+=(sender,key)=>{
                if(key.KeyCode==Keys.Up||key.KeyCode==Keys.Down) {
                    Value+=key.KeyCode==Keys.Up?step:-step;key.Handled=true;key.SuppressKeyPress=true;
                }
            };
            units=SettingsText(unit,9,false,true);units.AutoSize=false;units.TextAlign=ContentAlignment.MiddleCenter;
            units.Visible=hasUnit&&(current!=0||zeroText.Length==0);
            Func<int,WorkspaceButton> spin=delta=>{
                var button=SettingsButton("",20);button.IconOnly=true;button.LineIcon=delta>0?"chevron-up":"chevron-down";
                button.BackColor=BackColor;button.Size=new Size(23,15);
                button.AccessibleName=(delta>0?"Tăng ":"Giảm ")+label;
                button.Click+=delegate{Value+=delta*step;};return button;
            };
            increase=spin(1);decrease=spin(-1);
            Controls.AddRange(new Control[]{input,units,increase,decrease});PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs e) {
            base.OnLayout(e);
            if(input==null||units==null||increase==null||decrease==null)return;
            int arrows=Math.Max(10,Width-26),unitWidth=hasUnit?30:0;
            input.SetBounds(10,Math.Max(1,(Height-input.PreferredHeight)/2),Math.Max(1,arrows-unitWidth-13),input.PreferredHeight);
            units.SetBounds(arrows-unitWidth,2,unitWidth,Math.Max(1,Height-4));
            int half=Math.Max(1,(Height-6)/2);
            increase.SetBounds(arrows,3,21,half);
            decrease.SetBounds(arrows,3+half,21,half);
        }

        protected override void OnPaintBackground(PaintEventArgs e) {
            using(var bg=new SolidBrush(Parent==null?BackColor:Parent.BackColor))e.Graphics.FillRectangle(bg,ClientRectangle);
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if(Width<5||Height<5)return;
            using(var path=StudioShapes.Round(new Rectangle(1,1,Width-3,Height-3),8))
            using(var fill=new SolidBrush(BackColor))
            using(var edge=new Pen(input!=null&&input.Focused?Color.FromArgb(96,124,170):SettingsBorder)) {
                e.Graphics.FillPath(fill,path);e.Graphics.DrawPath(edge,path);
            }
        }

        void Set(int value,bool rewrite) {
            int clipped=Math.Max(min,Math.Min(max,value));
            bool changed=current!=clipped;
            current=clipped;
            if(rewrite)input.Text=DisplayValue();
            units.Visible=hasUnit&&(current!=0||zeroText.Length==0);
            if(changed&&ValueChanged!=null)ValueChanged(this,EventArgs.Empty);
        }
        internal int Value {get{return current;}set{Set(value,true);}}
        string DisplayValue(){return current==0&&zeroText.Length>0?zeroText:current.ToString(CultureInfo.InvariantCulture);}
    }
}
