using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;

// Windows OCR often omits a lone rank. Match isolated ink on a pale card
// against local font samples; ambiguous marks are left for manual correction.
static class CardGlyphs {
    const int W=16,H=22;
    sealed class Template {public char Rank;public bool[] Mask;public double Aspect;}
    static readonly Lazy<List<Template>> templates=new Lazy<List<Template>>(MakeTemplates);
    static bool[] Normalize(Rectangle box,Func<int,int,bool> ink){
        var result=new bool[W*H];
        for(int j=0;j<H;j++)for(int i=0;i<W;i++)
            result[j*W+i]=ink(box.X+(2*i+1)*box.Width/(2*W),box.Y+(2*j+1)*box.Height/(2*H));
        return result;
    }
    static List<Template> MakeTemplates(){
        var all=new List<Template>();
        foreach(string family in new[]{"Arial","Times New Roman"})foreach(FontStyle style in new[]{FontStyle.Regular,FontStyle.Bold})
        using(var font=new Font(family,38,style,GraphicsUnit.Pixel))
        using(var image=new Bitmap(65,68))using(var g=Graphics.FromImage(image)){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            foreach(char rank in "3456789JQKA2"){
                g.Clear(Color.White);g.DrawString(rank.ToString(),font,Brushes.Black,3,2);
                int l=65,r=0,t=68,b=0;
                for(int y=0;y<68;y++)for(int x=0;x<65;x++)if(image.GetPixel(x,y).G<140){
                    l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}
                var box=Rectangle.FromLTRB(l,t,r+1,b+1);
                all.Add(new Template{Rank=rank,Aspect=(double)box.Width/box.Height,Mask=Normalize(box,(x,y)=>image.GetPixel(x,y).G<140)});
            }
        }
        return all;
    }
    public static List<LandlordVision.Row> Table(Bitmap image){
        int w=image.Width,h=image.Height;
        var data=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        byte[] rgb=new byte[data.Stride*h];int stride=data.Stride;
        try{Marshal.Copy(data.Scan0,rgb,0,rgb.Length);}finally{image.UnlockBits(data);}
        Func<int,int,bool> white=(x,y)=>{int i=y*stride+4*x;return Math.Min(rgb[i],Math.Min(rgb[i+1],rgb[i+2]))>183;};
        Func<int,int,bool> ink=(x,y)=>{int i=y*stride+4*x;return rgb[i+1]<132 && rgb[i]<160;};
        int x0=w/5,x1=w*4/5,y0=h/5,y1=h*3/5;
        var seen=new bool[w*h];var queue=new int[w*h];var matches=new List<LandlordVision.Row>();
        for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
            int start=y*w+x;if(seen[start]||!ink(x,y))continue;
            int used=1,l=x,r=x,t=y,b=y;queue[0]=start;seen[start]=true;
            for(int k=0;k<used;k++){
                int px=queue[k]%w,py=queue[k]/w;
                l=Math.Min(l,px);r=Math.Max(r,px);t=Math.Min(t,py);b=Math.Max(b,py);
                for(int d=0;d<4;d++){
                    int i=px+(d==0?-1:d==1?1:0),j=py+(d==2?-1:d==3?1:0);
                    if(i<x0||i>=x1||j<y0||j>=y1)continue;
                    int index=j*w+i;if(seen[index]||!ink(i,j))continue;
                    seen[index]=true;queue[used++]=index;
                }
            }
            var box=Rectangle.FromLTRB(l,t,r+1,b+1);
            if(box.Height<9||box.Height>h*.14||box.Width<4||box.Width>box.Height*1.5||used<15)continue;
            if(!white(l-1,t-1)||!white(r+1,b+1)||!white(r+1,t-1)||!white(l-1,b+1))continue;
            var mask=Normalize(box,ink);var scores=new Dictionary<char,double>();
            foreach(var model in templates.Value){
                int diff=0;for(int i=0;i<mask.Length;i++)if(mask[i]!=model.Mask[i])diff++;
                double score=(double)diff/mask.Length+.15*Math.Abs(Math.Log((double)box.Width/box.Height/model.Aspect));
                if(!scores.ContainsKey(model.Rank)||score<scores[model.Rank])scores[model.Rank]=score;
            }
            var order=scores.OrderBy(v=>v.Value).Take(2).ToArray();
            string symbol=order[0].Value<.135 && order[1].Value-order[0].Value>.045?order[0].Key.ToString():"?";
            matches.Add(new LandlordVision.Row(symbol,(l+r)*.5/w,(t+b)*.5/h));
        }
        // Avoid constructing a partial combination from unmatched glyphs.
        return matches;
    }
}
