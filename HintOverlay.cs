using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// A click-through card that lists the analysed moves and their probabilities.
sealed class HintPanel : Form {
    readonly Font titleFont=new Font("Microsoft YaHei",9f,FontStyle.Bold);
    readonly Font rowFont=new Font("Microsoft YaHei",9f,FontStyle.Regular);
    readonly Font smallFont=new Font("Microsoft YaHei",8f,FontStyle.Regular);
    Analysis data;string side="";string gpu="";string note="";
    public HintPanel(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;BackColor=Color.FromArgb(18,22,27);
        DoubleBuffered=true;Opacity=.94;
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Native.SetWindowDisplayAffinity(Handle,0x11);}
    protected override CreateParams CreateParams {get {var p=base.CreateParams;p.ExStyle|=0x080000A0;return p;}}
    public void ShowAnalysis(Analysis a,Rectangle board,string sideName,string gpuName,string noteText){
        data=a;side=sideName;gpu=gpuName==null?"":gpuName;note=noteText==null?"":noteText;
        int rows=Math.Min(5,a.Candidates.Count);
        int width=334,height=62+rows*26+22;
        var area=Screen.FromRectangle(board).WorkingArea;
        int x=board.Right+10,y=board.Top;
        if(x+width>area.Right)x=board.Left-width-10;
        if(x<area.Left)x=Math.Max(area.Left,board.Left);
        if(y+height>area.Bottom)y=area.Bottom-height;
        if(y<area.Top)y=area.Top;
        Bounds=new Rectangle(x,y,width,height);
        if(!Visible)Show();
        Invalidate();
    }
    public void HidePanel(){if(Visible)Hide();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;if(data==null)return;
        g.Clear(Color.FromArgb(18,22,27));
        using(var border=new Pen(Color.FromArgb(70,86,100)))
            g.DrawRectangle(border,0,0,Width-1,Height-1);
        int rows=Math.Min(5,data.Candidates.Count);
        string header="中国象棋 · "+side+" · 深度 "+data.Depth+" · "+data.Nodes+" 节点";
        TextRenderer.DrawText(g,Fit(header,Width-24,titleFont),titleFont,new Rectangle(12,8,Width-24,20),Color.FromArgb(225,235,245),TextFormatFlags.Left|TextFormatFlags.NoPadding);
        for(int i=0;i<rows;i++){
            var c=data.Candidates[i];int top=36+i*26;
            var color=i==0?Color.FromArgb(86,220,140):Color.FromArgb(120,160,190);
            using(var brush=new SolidBrush(color))g.FillEllipse(brush,12,top+4,16,16);
            string rank=(i+1).ToString();
            TextRenderer.DrawText(g,rank,smallFont,new Rectangle(12,top+4,16,16),Color.FromArgb(10,20,15),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g,c.Text,rowFont,new Rectangle(34,top+2,110,20),Color.FromArgb(232,238,244),TextFormatFlags.Left|TextFormatFlags.NoPadding);
            string cp=(c.Cp>=ChessEngine.MateScore-500)?"绝杀":(c.Cp>0?"+"+c.Cp:c.Cp.ToString());
            TextRenderer.DrawText(g,cp,smallFont,new Rectangle(148,top+4,62,18),Color.FromArgb(150,170,185),TextFormatFlags.Left|TextFormatFlags.NoPadding);
            string pct=(c.Probability*100).ToString("0.0")+"%";
            TextRenderer.DrawText(g,pct,titleFont,new Rectangle(216,top+2,60,20),i==0?Color.FromArgb(120,235,165):Color.FromArgb(200,215,225),TextFormatFlags.Right|TextFormatFlags.NoPadding);
            int barWidth=(int)(Math.Max(0,Math.Min(1,c.Probability))*96);
            using(var track=new SolidBrush(Color.FromArgb(44,52,60)))g.FillRectangle(track,216,top+22,60,3);
            using(var fill=new SolidBrush(i==0?Color.FromArgb(86,220,140):Color.FromArgb(90,140,170)))g.FillRectangle(fill,216,top+22,Math.Min(60,barWidth),3);
        }
        string footer;
        if(data.External){
            string name=data.Engine;int sp=name.IndexOf(" v",StringComparison.Ordinal);
            if(sp>0)name=name.Substring(0,sp);
            footer="外部 · "+name+" · "+data.Kind;
            if(gpu.Length>0)footer+=" · "+ShortGpu(gpu);
        }else footer="内置搜索 · "+data.Kind+" · CPU";
        if(note.Length>0)footer+=" · "+note;
        TextRenderer.DrawText(g,Fit(footer,Width-24,smallFont),smallFont,new Rectangle(12,Height-24,Width-24,18),Color.FromArgb(120,135,150),TextFormatFlags.Left|TextFormatFlags.NoPadding);
    }
    static string ShortGpu(string name){
        return name.Replace("NVIDIA ","").Replace("GeForce ","").Replace(" GPU","");
    }
    static string Fit(string text,int width,Font font){
        if(text==null)return "";
        if(TextRenderer.MeasureText(text,font).Width<=width)return text;
        while(text.Length>0&&TextRenderer.MeasureText(text+"…",font).Width>width)text=text.Substring(0,text.Length-1);
        return text+"…";
    }
    protected override void Dispose(bool disposing){
        if(disposing){titleFont.Dispose();rowFont.Dispose();smallFont.Dispose();}
        base.Dispose(disposing);
    }
}
