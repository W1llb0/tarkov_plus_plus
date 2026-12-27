using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Globalization;

partial class Dashboard{
    bool inventoryOpen;
    sealed class SelectionOverlay:Form{
        readonly Bitmap snapshot;
        readonly Bitmap shaded;
        public SelectionOverlay(Bitmap source){
            snapshot=source;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
            shaded=new Bitmap(source);
            using var g=Graphics.FromImage(shaded);
            using var shade=new SolidBrush(Color.FromArgb(110,0,0,0));
            g.FillRectangle(shade,0,0,source.Width,source.Height);
            TextRenderer.DrawText(g,"  Выделите одну сетку по границам ячеек   ·   Esc — отменить  ",SystemFonts.MessageBoxFont,new Point(20,16),Ink,Accent);
        }
        protected override void Dispose(bool disposing){if(disposing)shaded.Dispose();base.Dispose(disposing);}
        public Rectangle Area {get;private set;}
        Point? start;
        protected override void OnPaintBackground(PaintEventArgs e){}
        protected override void OnPaint(PaintEventArgs e){
            var clip=e.ClipRectangle;
            e.Graphics.DrawImage(shaded,clip,clip,GraphicsUnit.Pixel);
            var active=Rectangle.Intersect(clip,Area);
            if(active.Width>0&&active.Height>0)e.Graphics.DrawImage(snapshot,active,active,GraphicsUnit.Pixel);
            if(Area.Width>0){using var border=new Pen(Accent,2);e.Graphics.DrawRectangle(border,Area);}
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left){DialogResult=DialogResult.Cancel;return;}
            start=e.Location;Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            if(start is not Point p)return;
            var old=Area;
            Area=Rectangle.Intersect(ClientRectangle,Rectangle.FromLTRB(Math.Min(p.X,e.X),Math.Min(p.Y,e.Y),Math.Max(p.X,e.X),Math.Max(p.Y,e.Y)));
            if(old==Area)return;
            using var dirty=new Region(Rectangle.Inflate(old,3,3));
            dirty.Union(Rectangle.Inflate(Area,3,3));
            var same=Rectangle.Intersect(old,Area);
            if(same.Width>6&&same.Height>6)dirty.Exclude(Rectangle.Inflate(same,-3,-3));
            Invalidate(dirty);
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(start==null)return;
            OnMouseMove(e);start=null;Capture=false;
            DialogResult=Area.Width>=32&&Area.Height>=32?DialogResult.OK:DialogResult.Cancel;
        }
    }
    static Bitmap? SelectArea(){
        var bounds=Screen.FromPoint(Cursor.Position).Bounds;
        using var screen=new Bitmap(bounds.Width,bounds.Height);
        using(var g=Graphics.FromImage(screen))g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
        using var picker=new SelectionOverlay(screen){StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,Bounds=bounds,
            TopMost=true,Cursor=Cursors.Cross,KeyPreview=true};
        picker.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape)picker.DialogResult=DialogResult.Cancel;};
        return picker.ShowDialog()==DialogResult.OK?screen.Clone(picker.Area,PixelFormat.Format32bppArgb):null;
    }
    static async Task<(byte[,] Gray,Reading[] Words)> Measure(Bitmap shot,string language){
        int w=shot.Width,h=shot.Height;
        var bits=shot.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        byte[] raw=new byte[bits.Stride*h];
        try{Marshal.Copy(bits.Scan0,raw,0,raw.Length);}finally{shot.UnlockBits(bits);}
        var gray=new byte[h,w];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int p=(y*w+x)*4;
            gray[y,x]=(byte)((raw[p]*29+raw[p+1]*150+raw[p+2]*77+128)>>8);
        }
        try{
            var engine=OcrEngine.TryCreateFromLanguage(new Language(language));
            if(engine!=null&&Math.Max(w,h)<=OcrEngine.MaxImageDimension){
                int factor=Math.Max(w,h)<=Math.Min(1600,OcrEngine.MaxImageDimension/2)?2:1;
                if(factor==2){
                    using var enlarged=new Bitmap(shot,w*2,h*2);
                    var info=enlarged.LockBits(new Rectangle(0,0,w*2,h*2),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
                    raw=new byte[info.Stride*h*2];
                    try{Marshal.Copy(info.Scan0,raw,0,raw.Length);}finally{enlarged.UnlockBits(info);}
                }
                using var image=SoftwareBitmap.CreateCopyFromBuffer(raw.AsBuffer(),BitmapPixelFormat.Bgra8,w*factor,h*factor,BitmapAlphaMode.Ignore);
                var all=(await engine.RecognizeAsync(image)).Lines.SelectMany(l=>l.Words)
                    .Select(t=>new Reading(t.Text,(t.BoundingRect.X+t.BoundingRect.Width/2)/factor,(t.BoundingRect.Y+t.BoundingRect.Height/2)/factor)).ToArray();
                return(gray,all);
            }
        }catch(COMException){}
        return(gray,[]);
    }
    async Task Inventory(){
        if(inventoryOpen||catalog==null||scanning)return;
        inventoryOpen=true;
        var prior=WindowState;
        try{
            popup.Hide();WindowState=FormWindowState.Minimized;await Task.Delay(350);
            using var shot=SelectArea();
            if(shot==null)return;
            WindowState=FormWindowState.Normal;Activate();
            var data=catalog;
            if(data==null)return;
            using var stream=typeof(Vision).Assembly.GetManifestResourceStream("Grid.bin")!;
            var vision=new Vision(data,stream);
            var (gray,words)=await Measure(shot,Language);
            using var f=Review(shot,data,vision,gray,words);
            f.ShowDialog(this);
        }catch(Exception e){MessageBox.Show("Сканирование не завершено. "+e.Message);}
        finally{inventoryOpen=false;WindowState=prior;}
    }
    Item? Choose(Catalog data,Item[] suggestions){
        using var f=Dialog("Уточните предмет",615,445);
        var text=Put(f,new TextBox{PlaceholderText="Поиск по всему каталогу"},20,18,572,32);
        var list=Put(f,new ListBox{HorizontalScrollbar=true,IntegralHeight=false},20,64,572,297);
        var ok=Put(f,new ActionButton(),20,379,572,44,"Подтвердить");ok.BackColor=Accent;ok.ForeColor=Ink;
        void Populate(){
            list.Items.Clear();
            list.Items.AddRange(text.Text==""?suggestions:data.Search(text.Text).ToArray());
            if(list.Items.Count>0)list.SelectedIndex=0;
        }
        Populate();text.TextChanged+=(_,_)=>Populate();
        ok.Click+=(_,_)=>{if(list.SelectedItem!=null)f.DialogResult=DialogResult.OK;};
        list.DoubleClick+=(_,_)=>ok.PerformClick();f.AcceptButton=ok;
        return f.ShowDialog()==DialogResult.OK?list.SelectedItem as Item:null;
    }
    Form Review(Bitmap shot,Catalog data,Vision vision,byte[,] gray,Reading[] words){
        var f=Dialog("Инвентарь • "+Mode,960,700);
        var (cols,rows)=Vision.Estimate(gray);
        Put(f,new Label(),18,10,200,40,"Сетка   •   столбцы × ряды");
        NumericUpDown Spinner(int x,int n)=>Put(f,new NumericUpDown{Minimum=1,Maximum=50,Value=Math.Clamp(n,1,50)},x,17,60,32);
        var nx=Spinner(225,cols);var ny=Spinner(305,rows);
        Put(f,new Label(),289,11,16,38,"×");
        var redo=Put(f,new ActionButton(),380,12,175,38,"Пересчитать");
        redo.BackColor=Accent;redo.ForeColor=Ink;
        var add=Put(f,new ActionButton(),570,12,125,38,"+ Предмет");
        var total=Put(f,new Label(),702,9,242,42);total.Font=new Font("Segoe UI Semibold",12);total.ForeColor=Mint;total.TextAlign=ContentAlignment.MiddleRight;
        var preview=Put(f,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Image=shot},18,66,535,242);
        var note=Put(f,new Label(),575,68,362,157,"Совместите линии с ячейками. При необходимости исправьте размер сетки и пересчитайте.\n\nПроверьте стаки и похожие иконки. В сумму входят только отмеченные строки по лучшей цене после комиссии.");
        note.ForeColor=Muted;
        var status=Put(f,new Label(),575,229,363,76);status.ForeColor=Accent;
        var grid=Table(f,320,360,("Предмет",280),("Ячейка",87),("Шт.",68),("Сумма",128),("Выбор",104),("Готово",100));
        grid.Columns[2].ReadOnly=false;grid.Columns[5].HeaderText="В итоге";
        void Calc(){
            long sum=0;int pending=0;
            foreach(DataGridViewRow row in grid.Rows){
                var p=(Pick)row.Tag!;
                var amount=p.Candidates[0].Profit(p.Qty,prefs.Discount);
                row.Cells[0].Value=Title(p.Candidates[0]);row.Cells[2].Value=p.Qty;row.Cells[3].Value=Item.Money(amount);
                row.Cells[5].Style.ForeColor=p.Confident?Mint:Accent;row.Cells[5].Value=p.Confident?"✓ Да":"+ Включить";row.DefaultCellStyle.ForeColor=p.Confident?White:Accent;
                if(p.Confident)sum+=amount;else pending++;
            }
            total.Text="Итого   "+Item.Money(sum);
            status.Text=$"Найдено: {grid.RowCount}    ·    На проверку: {pending}\nНе найдено на экране? Добавьте вручную.";
            preview.Invalidate();
        }
        void Append(Pick p){
            var row=grid.Rows[grid.Rows.Add("",p.X<0?"Вручную":$"{p.X+1} × {p.Y+1}",p.Qty,"","Изменить","")];row.Tag=p;
        }
        int[] alignedX=[],alignedY=[];
        preview.Paint+=(_,e)=>{
            float scale=Math.Min(preview.Width/(float)shot.Width,preview.Height/(float)shot.Height);
            float w=scale*shot.Width,h=scale*shot.Height,x=(preview.Width-w)/2,y=(preview.Height-h)/2;
            using var pen=new Pen(Color.FromArgb(145,255,255,255));
            float X(int n)=>x+(alignedX.Length==cols+1?Math.Clamp(alignedX[n]*scale,0,w):w*n/cols);
            float Y(int n)=>y+(alignedY.Length==rows+1?Math.Clamp(alignedY[n]*scale,0,h):h*n/rows);
            for(int j=0;j<=cols;j++)e.Graphics.DrawLine(pen,X(j),y,X(j),y+h);
            for(int j=0;j<=rows;j++)e.Graphics.DrawLine(pen,x,Y(j),x+w,Y(j));
            if(grid.CurrentRow?.Tag is Pick p&&p.X>=0){
                using var focus=new Pen(Accent,3);
                e.Graphics.DrawRectangle(focus,X(p.X),Y(p.Y),X(p.X+p.W)-X(p.X),Y(p.Y+p.H)-Y(p.Y));
            }
        };
        grid.SelectionChanged+=(_,_)=>preview.Invalidate();
        grid.CellContentClick+=(_,e)=>{
            if(e.RowIndex<0)return;
            var row=grid.Rows[e.RowIndex];var p=(Pick)row.Tag!;
            if(e.ColumnIndex==5)row.Tag=p with{Confident=!p.Confident};
            if(e.ColumnIndex==4&&Choose(data,p.Candidates) is Item item)
                row.Tag=p with{Candidates=[item],Qty=Math.Clamp(p.Qty,1,Math.Max(1,item.Stack)),Confident=true};
            Calc();
        };
        grid.CellEndEdit+=(_,e)=>{
            var row=grid.Rows[e.RowIndex];var p=(Pick)row.Tag!;
            if(int.TryParse(row.Cells[2].Value?.ToString(),out var n)&&n>0)row.Tag=p with{Qty=Math.Min(1000000,n),Confident=true};
            Calc();
        };
        add.Click+=(_,_)=>{if(Choose(data,[]) is Item i){Append(new Pick(-1,-1,1,1,[i],1,true,1));Calc();}};
        async Task Run(){
            if(!redo.Enabled)return;
            int c=(int)nx.Value,r=(int)ny.Value;
            if(shot.Width/c<23||shot.Height/r<23||c*r>600){status.Text="Проверьте размер сетки. Максимум 600 ячеек.";return;}
            if(grid.RowCount>0&&MessageBox.Show(f,"Заменить текущие результаты и ручные правки?","Сканирование",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            cols=c;rows=r;grid.Rows.Clear();status.Text="Сравнение с каталогом…";preview.Invalidate();
            redo.Enabled=add.Enabled=nx.Enabled=ny.Enabled=false;
            try{
                var picks=await Task.Run(()=>vision.Match(gray,cols,rows,words));
                if(f.IsDisposed)return;
                alignedX=vision.Columns;alignedY=vision.Rows;
                foreach(var pick in picks)Append(pick);
                Calc();
            }catch(Exception ex){if(!f.IsDisposed)status.Text=ex.Message;}
            finally{if(!f.IsDisposed)redo.Enabled=add.Enabled=nx.Enabled=ny.Enabled=true;}
        }
        redo.Click+=async (_,_)=>await Run();f.Shown+=async (_,_)=>await Run();
        return f;
    }
}
