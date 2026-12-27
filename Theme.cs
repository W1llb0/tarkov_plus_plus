using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

partial class Dashboard {
    internal static readonly Color Ink=Hex(0x101316),Surface=Hex(0x1a1e23),Field=Hex(0x272d34),
        Accent=Hex(0xffbf60),Muted=Hex(0xabb4be),White=Hex(0xf4f5f7),Mint=Hex(0x76e2bb),
        Edge=Hex(0x32383f),Selected=Hex(0x393126),Gain=Hex(0x183932);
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
            case "logo":
                using(var brush=new SolidBrush(color))
                for(int n=0;n<2;n++){
                    float a=n*15-8;
                    g.FillPolygon(brush,new PointF[]{new(a-1,-12),new(a+6,-12),new(a+4,-3),new(a+9,-3),new(a+8,3),new(a+3,3),new(a+1,12),new(a-6,12),new(a-4,3),new(a-9,3),new(a-8,-3),new(a-3,-3)});
                }break;
        }
        g.Restore(state);
    }
    internal class ActionButton:Button{
        public string Symbol="";
        public Color Canvas=Ink;
        public bool Active;
        bool hover;
        public ActionButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Canvas);g.SmoothingMode=SmoothingMode.AntiAlias;
            float s=DeviceDpi/96f;
            var bg=hover&&Enabled?ControlPaint.Light(BackColor,.10f):BackColor;
            var fg=Enabled?ForeColor:Muted;
            Box(g,new RectangleF(1,1,Width-2,Height-2),bg,(int)(8*s),Focused&&ShowFocusCues?White:Active?Accent:null);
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
