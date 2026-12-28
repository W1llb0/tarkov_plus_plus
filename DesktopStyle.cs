using System.Drawing.Drawing2D;

partial class Dashboard {
    static Bitmap Illustration(string file,int width,int height){
        using var stream=typeof(Dashboard).Assembly.GetManifestResourceStream(file)!;
        using var source=Image.FromStream(stream);
        var result=new Bitmap(width,height);
        using var g=Graphics.FromImage(result);
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.DrawImage(source,0,0,width,height);
        return result;
    }
    readonly Bitmap panorama=Illustration("field.jpg",696,232),brand=Illustration("avatar.jpg",100,100);
    readonly Font heading=new("Segoe UI",15,FontStyle.Bold);
    readonly ActionButton favorite=new(){Canvas=Surface,Symbol="star"},stars=new(){Canvas=Surface,Symbol="star"};
    readonly ActionButton plus=new(){Canvas=Gain,Symbol="plus"},minus=new(){Canvas=Gain,Symbol="minus"};
    readonly Label recommendation=new();
    bool onlyStars;

    // Keep the native numeric editor and keyboard behavior. Adjacent buttons handle stepping.
    sealed class QuantityField:NumericUpDown{
        protected override void OnLayout(LayoutEventArgs e){
            base.OnLayout(e);
            foreach(Control c in Controls){
                if(c is TextBoxBase)c.Bounds=ClientRectangle;
                else c.Visible=false;
            }
        }
    }
    void InitExtras(){
        Add(stars,305,189,39,39,"",10,false,Field,Muted);
        stars.AccessibleName="Показать избранное";tips.SetToolTip(stars,"Избранное в этом режиме");
        stars.Click+=(_,_)=>{
            onlyStars=!onlyStars;
            stars.ForeColor=onlyStars?Ink:Muted;
            stars.BackColor=onlyStars?Accent:Field;
            stars.Symbol=onlyStars?"saved":"star";
            stars.AccessibleName=onlyStars?"Показать подборку":"Показать избранное";
            tips.SetToolTip(stars,stars.AccessibleName);
            if(query.Text.Length>0)query.Clear();else Search();
        };
        Add(favorite,933,84,41,40,"",10,false,Field,Muted);
        favorite.Click+=(_,_)=>{
            if(results.SelectedItem is not Item item)return;
            if(!prefs.Favorites.Add(item.Id))prefs.Favorites.Remove(item.Id);
            SavePrefs();
            if(onlyStars)Search();
        };
        Add(minus,797,338,40,36,"",10,false,Field,White);
        Add(plus,918,338,40,36,"",10,false,Field,White);
        minus.AccessibleName="Уменьшить количество";plus.AccessibleName="Увеличить количество";
        quantity.AccessibleName="Количество предметов";
        minus.Click+=(_,_)=>quantity.DownButton();
        plus.Click+=(_,_)=>quantity.UpButton();
        FormClosed+=(_,_)=>{panorama.Dispose();brand.Dispose();heading.Dispose();};
    }
    void DrawMasthead(Graphics g){
        g.DrawImage(brand,12,10,44,44);
        g.DrawImage(panorama,10,70,348,110);
        using var shadow=new LinearGradientBrush(new Rectangle(10,70,348,110),Color.FromArgb(120,Ink),Color.Transparent,0f);
        g.FillRectangle(shadow,10,70,348,110);
        using var orange=new SolidBrush(Accent);
        using var white=new SolidBrush(White);
        // Graphics is in logical 96-dpi units, so scale a pixel font with the canvas.
        using var small=new Font("Segoe UI",11,FontStyle.Bold,GraphicsUnit.Pixel);
        using var large=new Font(heading.FontFamily,23,FontStyle.Bold,GraphicsUnit.Pixel);
        g.DrawString(onlyStars?"ИЗБРАННОЕ":"БАРАХОЛКА",large,white,23,116);
        g.DrawString("TARKOV.DEV   /   "+Mode.ToUpperInvariant(),small,orange,25,98);
    }
}
