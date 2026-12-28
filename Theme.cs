using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

partial class Dashboard {
    internal static readonly Color Ink=Hex(0x101111),Surface=Hex(0x1a1c1c),Field=Hex(0x282b2b),
        Accent=Hex(0xffb566),Muted=Hex(0xb6b9b6),White=Hex(0xf6f3eb),Mint=Hex(0xa6e5bb),
        Edge=Hex(0x373b39),Selected=Hex(0x392e22),Gain=Hex(0x20352b);
    static Color Hex(int rgb)=>Color.FromArgb(unchecked((int)0xff000000)|rgb);
    internal static void Box(Graphics g,RectangleF r,Color fill,int radius=9,Color? stroke=null){
        if(r.Width<2||r.Height<2)return;
        float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
        using var path=new GraphicsPath();
        path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();
        using var brush=new SolidBrush(fill);g.FillPath(brush,path);
        if(stroke.HasValue){using var pen=new Pen(stroke.Value);g.DrawPath(pen,path);}
    }
    internal static void Glyph(Graphics g,string icon,float x,float y,Color color){
        var state=g.Save();g.TranslateTransform(x,y);g.SmoothingMode=SmoothingMode.AntiAlias;
        using var p=new Pen(color,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        switch(icon){
            case "scan":
                foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1}){
                    g.DrawLine(p,8*sx,8*sy,8*sx,4*sy);g.DrawLine(p,8*sx,8*sy,4*sx,8*sy);
                }
                g.DrawLine(p,-6,0,6,0);break;
            case "find":g.DrawEllipse(p,-8,-8,12,12);g.DrawLine(p,3,3,8,8);break;
            case "sync":g.DrawArc(p,-7,-7,14,14,-60,275);g.DrawLine(p,5,-6,1,-6);g.DrawLine(p,5,-6,5,-10);break;
            case "stack":
                g.DrawPolygon(p,new Point[]{new(-9,-4),new(0,-9),new(9,-4),new(0,1)});
                for(int n=0;n<2;n++){g.DrawLine(p,-9,n*4,0,5+n*4);g.DrawLine(p,9,n*4,0,5+n*4);}
                break;
            case "tune":
                for(int n=0;n<3;n++){int h=n*6-6,v=n==1?-3:3;
                    g.DrawLine(p,-8,h,v-2,h);g.DrawEllipse(p,v-2,h-2,4,4);g.DrawLine(p,v+2,h,8,h);}
                break;
            case "cross":g.DrawLine(p,-5,-5,5,5);g.DrawLine(p,5,-5,-5,5);break;
            case "star":case "saved":
                var points=Enumerable.Range(0,10).Select(k=>{
                    double a=Math.PI*k/5-Math.PI/2,r=k%2==0?10:4.7;
                    return new PointF((float)(Math.Cos(a)*r),(float)(Math.Sin(a)*r));
                }).ToArray();
                if(icon=="saved"){using var brush=new SolidBrush(color);g.FillPolygon(brush,points);}
                g.DrawPolygon(p,points);break;
            case "plus":g.DrawLine(p,0,-6,0,6);goto case "minus";
            case "minus":g.DrawLine(p,-6,0,6,0);break;
        }
        g.Restore(state);
    }
    internal class ActionButton:Button{
        public string Symbol="";
        public Color Canvas=Ink;
        public bool Active,Tab;
        bool hover;
        public ActionButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Canvas);g.SmoothingMode=SmoothingMode.AntiAlias;
            float s=DeviceDpi/96f;
            var bg=hover&&Enabled?ControlPaint.Light(BackColor,.045f):BackColor;
            var fg=Enabled?ForeColor:Muted;
            Box(g,new RectangleF(1,1,Width-2,Height-2),bg,(int)(5*s),Focused&&ShowFocusCues?White:null);
            if(Tab&&Active){using var bar=new SolidBrush(Accent);g.FillRectangle(bar,8*s,Height-3*s,Width-16*s,3*s);}
            var rect=ClientRectangle;
            if(Symbol!=""){
                int icon=Text.Length==0?Width/2:(int)(s*21);
                var state=g.Save();g.ScaleTransform(s,s);Glyph(g,Symbol,icon/s,Height/(2*s),fg);g.Restore(state);
                rect.X+=(int)(s*23);rect.Width-=rect.X;
            }
            TextRenderer.DrawText(g,Text,Font,rect,fg,TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis);
        }
    }
    sealed class ListPane:ListBox{
        public ListPane(){SetStyle(ControlStyles.OptimizedDoubleBuffer,true);}
        [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]static extern int SetWindowTheme(IntPtr hwnd,string sub,string? id);
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SetWindowTheme(Handle,"DarkMode_Explorer",null);}
    }
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
    static void ThemeWindow(Form f){
        f.HandleCreated+=(_,_)=>{int on=1;DwmSetWindowAttribute(f.Handle,20,ref on,4);};
        f.Icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
    }
}
