using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

sealed partial class AtlasWindow {
    static readonly string Charts=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TarkovPlus","Charts");
    static string CustomPath(string key)=>Path.Combine(Charts,key+".png");
    void SelectChart(){
        var chartKey=plan.ChartKey;
        StopAuto("Авто выключено для настройки карты");
        using var pick=new OpenFileDialog{Title="Собственная карта для авто · "+plan.Title,Filter="Карты PNG и JPEG|*.png;*.jpg;*.jpeg"};
        if(pick.ShowDialog(this)!=DialogResult.OK)return;
        try{
            using var image=Image.FromFile(pick.FileName);
            if((long)image.Width*image.Height>64000000)throw new InvalidDataException("Слишком большая карта (максимум 64 Мп)");
            using var dialog=new Form{Text="Привязка карты · "+plan.Title,StartPosition=FormStartPosition.CenterParent,
                ClientSize=new(860,640),MinimumSize=new(580,420),BackColor=Ink,ForeColor=Color.White,Font=Font};
            var view=new PictureBox{Dock=DockStyle.Fill,Image=image,SizeMode=PictureBoxSizeMode.Zoom,Cursor=Cursors.Cross};
            var tip=new Label{Dock=DockStyle.Top,Height=33,TextAlign=ContentAlignment.MiddleCenter,
                Text="Выбери три удалённых друг от друга ориентира треугольником. Щёлкни каждый на своём плане."};
            var strip=new Panel{Dock=DockStyle.Bottom,Height=42,Padding=new Padding(8)};
            var save=new Button{Dock=DockStyle.Right,Width=132,Text="Применить",Enabled=false,FlatStyle=FlatStyle.Flat};
            var back=new Button{Dock=DockStyle.Right,Width=100,Text="Назад",FlatStyle=FlatStyle.Flat};
            var list=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
            var items=names.RootElement.GetProperty(mapKey).EnumerateArray().Select(p=>
                (Title:p[3].GetString()!,At:new PointF(p[0].GetSingle()/100000,p[1].GetSingle()/100000))).ToList();
            items.AddRange(options.Where(d=>d.Exit).Select(d=>(d.Name,new PointF(d.U,d.V))));
            foreach(var item in items)list.Items.Add(item.Title);
            list.SelectedIndex=0;
            var anchors=new List<(PointF From,PointF To,string Name)>();
            RectangleF Area(){
                float f=Math.Min((float)view.Width/image.Width,(float)view.Height/image.Height);
                return new((view.Width-image.Width*f)/2,(view.Height-image.Height*f)/2,image.Width*f,image.Height*f);
            }
            view.Paint+=(_,e)=>{
                var r=Area();
                foreach(var a in anchors){
                    float x=r.X+a.From.X*r.Width,y=r.Y+a.From.Y*r.Height;
                    e.Graphics.FillEllipse(Brushes.Orange,x-6,y-6,12,12);
                    TextRenderer.DrawText(e.Graphics,a.Name,Font,new Point((int)x+8,(int)y-9),Color.White,Ink);
                }
            };
            view.MouseClick+=(_,e)=>{
                var r=Area();
                if(e.Button!=MouseButtons.Left||anchors.Count==3||!r.Contains(e.Location))return;
                var item=items[list.SelectedIndex];
                if(anchors.Any(a=>a.To==item.At))return;
                anchors.Add((new((e.X-r.X)/r.Width,(e.Y-r.Y)/r.Height),item.At,item.Title));
                save.Enabled=anchors.Count==3;view.Invalidate();
                list.SelectedIndex=(list.SelectedIndex+1)%items.Count;
            };
            back.Click+=(_,_)=>{if(anchors.Count>0)anchors.RemoveAt(anchors.Count-1);save.Enabled=false;view.Invalidate();};
            save.Click+=(_,_)=>{
                var src=anchors.Select(a=>a.From).ToArray();
                var dst=anchors.Select(a=>a.To).ToArray();
                if(!Valid(src)||!Valid(dst)){tip.Text="Точки слишком близки или лежат на прямой. Измени привязку.";return;}
                dialog.DialogResult=DialogResult.OK;
            };
            strip.Controls.Add(list);strip.Controls.Add(back);strip.Controls.Add(save);
            dialog.Controls.Add(view);dialog.Controls.Add(tip);dialog.Controls.Add(strip);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            using var aligned=Align(image,anchors.Select(a=>a.From).ToArray(),anchors.Select(a=>a.To).ToArray(),plan.FieldSize());
            Directory.CreateDirectory(Charts);
            var file=CustomPath(chartKey);
            aligned.Save(file+".tmp",ImageFormat.Png);File.Move(file+".tmp",file,true);
            plan.ReloadChart();help.Text="Собственная карта сохранена для авто";
        }catch(Exception e) when(e is IOException or ArgumentException or UnauthorizedAccessException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException){
            help.Text="Не удалось загрузить карту · проверь размер и формат";
        }
    }
    static bool Valid(PointF[] p)=>Math.Abs((p[1].X-p[0].X)*(p[2].Y-p[0].Y)-(p[1].Y-p[0].Y)*(p[2].X-p[0].X))>.012;
    static Bitmap Align(Image image,PointF[] src,PointF[] dst,Size size){
        var box=new RectangleF(0,0,1,1);
        using var from=new Matrix(box,src);
        using var to=new Matrix(box,dst);
        from.Invert();from.Multiply(to,MatrixOrder.Append);from.Scale(size.Width,size.Height,MatrixOrder.Append);
        PointF[] corners=[new(0,0),new(1,0),new(0,1)];from.TransformPoints(corners);
        var result=new Bitmap(size.Width,size.Height);
        using var g=Graphics.FromImage(result);
        g.Clear(Ink);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(image,corners);
        return result;
    }
    sealed partial class PlanCanvas{
        public void ReloadChart(){field?.Dispose();field=null;Invalidate();}
        public Size FieldSize()=>Field().Size;
    }
}
