using System.Text.RegularExpressions;

record MatchResult(Item Item, int Penalty,Item[]? Variants=null){
    public string Range(){
        static string Prices(IEnumerable<int> prices){
            var p=prices.Where(n=>n>0).Distinct().Order().ToArray();
            return p.Length switch{0=>"нет цен",1=>Item.Money(p[0]),_=>Item.Money(p[0])+" – "+Item.Money(p[^1])};
        }
        var rows=Variants!;
        return $"Одинаковое название у {rows.Length} вариантов\nБарахолка   {Prices(rows.Select(i=>i.Flea))}\nТорговцы   {Prices(rows.Select(i=>i.Best))}\nПо доступным ценам до комиссии";
    }
}
partial class Catalog
{
    // OCR often switches alphabets within the model and caliber.
    static string Fold(string key) => string.Create(key.Length,key,(span,s)=>{
        const string src="авекмнорстухі", dst="abekmhopctyxi";
        for(int i=0;i<s.Length;i++){
            int at=src.IndexOf(s[i]);
            span[i]=at<0?s[i]:dst[at];
        }
    });
    readonly ILookup<string,Item> duplicates=rows.SelectMany(i=>new[]{Key(i.Ru),Key(i.En)}.Distinct().Select(k=>(k,i))).ToLookup(x=>x.k,x=>x.i);
    readonly Dictionary<Item,string[]> searchIndex=rows.ToDictionary(i=>i,i=>i.Aliases.Select(Fold).Distinct().ToArray());
    static Dictionary<string,Item?> Index(IEnumerable<(string Name,Item Item)> names){
        var result=new Dictionary<string,Item?>();
        foreach(var (name,item) in names){
            if(name.Length==0)continue;
            if(!result.TryAdd(name,item)&&result[name]!=item)result[name]=null;
        }
        return result;
    }
    readonly Dictionary<string,Item?> full=Index(rows.SelectMany(i=>new[]{i.Ru,i.En}.Select(n=>(Fold(Key(n)),i))));
    readonly Dictionary<string,Item?> aliases=Index(rows.SelectMany(i=>i.Aliases.Select(a=>(Fold(a),i))));
    readonly ILookup<int,(string Name,Item Item)> lengths=rows.SelectMany(i=>new[]{i.Ru,i.En}.Select(n=>(Name:Fold(Key(n)),Item:i))).ToLookup(x=>x.Name.Length);
    static readonly Regex Extra=new(@"\s*(?:[\[(]?\s*\d+(?:[.,]\d+)?\s*(?:/\s*\d+|%|кг|kg|шт\.?)\s*[\])]?|[xх×]\s*\d+\s*шт\.?)\s*$",RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100));
    public bool Ambiguous(string text)=>aliases.TryGetValue(Fold(Key(text)),out var hit)&&hit==null;
    public Item? Identify(string text)=>MatchName(text) is {Variants:null} hit?hit.Item:null;
    public MatchResult? MatchName(string text,bool approximate=true){
        string key=Key(text.Replace('×','x'));
        if(exact.TryGetValue(key,out var item)){
            if(item!=null)return new(item,0);
            var variants=duplicates[key].ToArray();
            return new(variants[0],0,variants);
        }
        string k=Fold(key);
        if(full.TryGetValue(k,out item))return item==null?null:new(item,1);
        if(k.Length>=2&&aliases.TryGetValue(k,out item)&&item!=null)return new(item,16);
        string clean=Extra.Replace(text,"");
        if(clean!=text&&MatchName(clean,false) is {} stripped)return stripped with{Penalty=stripped.Penalty+3};
        if(k.Length<8||k.Length>180)return null;
        // Allow surrounding UI text but prefer the longest complete name.
        for(int trim=1;trim<=Math.Min(18,k.Length-8);trim++){
            Item? found=null;
            for(int start=0;start<=trim;start++){
                if(!full.TryGetValue(k.Substring(start,k.Length-trim),out var candidate)||candidate==null)continue;
                if(found!=null&&candidate!=found)return null;
                found=candidate;
            }
            if(found!=null)return new(found,10+trim);
        }
        if(!approximate)return null;
        int max=Math.Min(4,Math.Max(1,k.Length/12)),best=max+1;
        Item? match=null;
        for(int len=k.Length-max;len<=k.Length+max;len++)
        foreach(var (name,row) in lengths[len]){
            if(!SameNumbers(k,name))continue;
            int d=Distance(k,name,Math.Min(max,best));
            if(d>max||d>best)continue;
            if(d==best&&match!=row){match=null;continue;}
            best=d;match=row;
        }
        return match==null?null:new(match,18+best*3);
    }
    static bool SameNumbers(string a,string b){
        int j=0;
        foreach(char c in a){
            if(!char.IsDigit(c))continue;
            while(j<b.Length&&!char.IsDigit(b[j]))j++;
            if(j==b.Length||b[j++]!=c)return false;
        }
        while(j<b.Length)if(char.IsDigit(b[j++]))return false;
        return true;
    }
    static int Distance(string a,string b,int limit){
        Span<int> row=stackalloc int[b.Length+1];
        for(int j=0;j<=b.Length;j++)row[j]=j;
        for(int i=1;i<=a.Length;i++){
            int prev=row[0],min=row[0]=i;
            for(int j=1;j<=b.Length;j++){
                int old=row[j];
                row[j]=Math.Min(Math.Min(old,row[j-1])+1,prev+(a[i-1]==b[j-1]?0:1));
                min=Math.Min(min,row[j]);prev=old;
            }
            if(min>limit)return limit+1;
        }
        return row[b.Length];
    }
}

record Fragment(string Text,double X,double Y,double Right,double Height){
    double Distance=>Math.Sqrt(Math.Pow(Math.Max(0,Math.Max(X,-Right)),2)+Math.Pow(Y+Height/2,2));
    public static MatchResult? Resolve(List<Fragment> lines,Catalog catalog,out string? ambiguous){
        var hits=new List<(MatchResult Match,double Score)>();
        ambiguous=null;
        foreach(var first in lines.Where(l=>l.Distance<145).OrderBy(l=>l.Distance).Take(10)){
            var line=first;
            string text=line.Text;
            for(int count=1;count<=4;count++){
                var match=catalog.MatchName(text);
                if(match!=null){
                    double score=first.Distance+match.Penalty-Math.Min(text.Length,60)*.35;
                    hits.Add((match,score));
                }else if(first.Distance<65&&catalog.Ambiguous(text))ambiguous??=text;
                var next=lines.Where(l=>l.Y-line.Y>line.Height*.55&&l.Y-line.Y<Math.Max(32,line.Height*2.35)
                    &&Math.Abs(l.X-first.X)<55).OrderBy(l=>l.Y+Math.Abs(l.X-first.X)*.3).FirstOrDefault();
                if(next==null)break;
                text+=" "+next.Text;
                line=next;
            }
        }
        return hits.OrderBy(h=>h.Score).FirstOrDefault().Match;
    }
}
