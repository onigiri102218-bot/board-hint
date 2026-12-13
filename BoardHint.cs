using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;
using System.Windows.Forms;

static class Native {
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h,StringBuilder text,int length);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWinProc cb, IntPtr lParam);
    public delegate bool EnumWinProc(IntPtr h, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out RectangleEdges r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
    [StructLayout(LayoutKind.Sequential)] public struct RectangleEdges {public int left,top,right,bottom;}
}

sealed class Marker : Form {
    Point[] directions=new Point[0];
    int rank;
    public Marker() {
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
        BackColor=TransparencyKey=Color.Magenta;
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Native.SetWindowDisplayAffinity(Handle,0x11);}
    protected override CreateParams CreateParams {get {var p=base.CreateParams; p.ExStyle|=0x080800A0; return p;}}
    protected override void OnPaint(PaintEventArgs e) {
        var ring=new Rectangle(3,3,Width-7,Height-7);
        Color accent=rank>0?Color.DeepSkyBlue:Color.SpringGreen;
        using(var edge=new Pen(rank>0?Color.FromArgb(0,45,65):Color.FromArgb(0,65,53),rank>0?4:5))
        using(var ink=new Pen(accent,rank>0?2:3)) {
            e.Graphics.DrawEllipse(edge,ring); e.Graphics.DrawEllipse(ink,ring);
        }
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        float cx=ClientSize.Width/2f,cy=ClientSize.Height/2f;
        if(rank>0){
            using(var badge=new SolidBrush(Color.FromArgb(25,60,85)))
            using(var f=new Font("Microsoft YaHei",7f,FontStyle.Bold))
            using(var glow=new SolidBrush(Color.FromArgb(120,200,230))){
                e.Graphics.FillEllipse(badge,0,0,15,15);
                e.Graphics.DrawString(rank.ToString(),f,glow,3,-1);
            }
        }
        using(var pen=new Pen(Color.DeepSkyBlue,2)){
            pen.EndCap=LineCap.ArrowAnchor;
            foreach(Point d in directions){
                float length=(float)Math.Sqrt(d.X*d.X+d.Y*d.Y);
                if(length<1e-3f)continue;
                e.Graphics.DrawLine(pen,cx+d.X*cx*.16f/length,cy+d.Y*cy*.16f/length,
                    cx+d.X*cx*.78f/length,cy+d.Y*cy*.78f/length);
            }
        }
    }
    public void Place(Point p,double step,Point[] rays) {
        directions=rays;rank=0;
        int radius=Math.Max(8,(int)(step*.39));
        Bounds=new Rectangle(p.X-radius,p.Y-radius,2*radius+1,2*radius+1);
        if(!Visible) Show();
        Invalidate();
    }
    public void PlaceRank(Point p,double step,int label) {
        rank=label;directions=new Point[0];
        int radius=Math.Max(8,(int)(step*.39));
        Bounds=new Rectangle(p.X-radius,p.Y-radius,2*radius+1,2*radius+1);
        if(!Visible) Show();
        Invalidate();
    }
}

sealed class Trajectory : Form {
    Point from,to; double step;
    [StructLayout(LayoutKind.Sequential)] struct POINT {public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] struct SIZE {public int X,Y;}
    [StructLayout(LayoutKind.Sequential, Pack=1)] struct BLENDFUNCTION {public byte BlendOp,BlendFlags,SourceConstantAlpha,AlphaFormat;}
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr screen,ref POINT dst,ref SIZE size,IntPtr src,ref POINT srcPt,int color,ref BLENDFUNCTION blend,int flags);
    public Trajectory() {
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
        BackColor=Color.Black;
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Native.SetWindowDisplayAffinity(Handle,0x11);}
    protected override CreateParams CreateParams {get {var p=base.CreateParams; p.ExStyle|=0x080800A0; return p;}}
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){}
    public void Place(Point a,Point b,double size) {
        from=a;to=b;step=size;
        int pad=Math.Max(18,(int)(size*.75));
        int l=Math.Min(a.X,b.X)-pad,t=Math.Min(a.Y,b.Y)-pad;
        int r=Math.Max(a.X,b.X)+pad,bo=Math.Max(a.Y,b.Y)+pad;
        Bounds=new Rectangle(l,t,Math.Max(1,r-l),Math.Max(1,bo-t));
        if(!Visible)Show();
        RenderLayered();
    }
    void Draw(Graphics g) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var a=new PointF(from.X-Bounds.X,from.Y-Bounds.Y);
        var b=new PointF(to.X-Bounds.X,to.Y-Bounds.Y);
        double dx=b.X-a.X,dy=b.Y-a.Y,len=Math.Sqrt(dx*dx+dy*dy);
        if(len<2)return;
        float ux=(float)(dx/len),uy=(float)(dy/len);
        float start=Math.Max(4f,(float)(step*.42)),end=Math.Max(5f,(float)(step*.44));
        var p0=new PointF(a.X+ux*start,a.Y+uy*start);
        var p1=new PointF(b.X-ux*end,b.Y-uy*end);
        if((p1.X-p0.X)*ux+(p1.Y-p0.Y)*uy<=0)return;
        float ah=Math.Max(8f,(float)(step*.30));
        var tip=p1;
        var baseP=new PointF(tip.X-ux*ah,tip.Y-uy*ah);
        var perp=new PointF(-uy,ux);
        var left=new PointF(baseP.X+perp.X*ah*.52f,baseP.Y+perp.Y*ah*.52f);
        var right=new PointF(baseP.X-perp.X*ah*.52f,baseP.Y-perp.Y*ah*.52f);
        Color accent=Color.FromArgb(72,235,145);
        using(var glow=new Pen(Color.FromArgb(95,0,0,0),7f)) {
            glow.StartCap=LineCap.Round;glow.EndCap=LineCap.Round;
            g.DrawLine(glow,p0,p1);
        }
        using(var pen=new Pen(accent,2.8f)) {
            pen.DashPattern=new float[]{3.6f,2.8f};
            pen.DashCap=DashCap.Round;pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;
            g.DrawLine(pen,p0,p1);
        }
        using(var brush=new SolidBrush(accent)) g.FillPolygon(brush,new[]{tip,left,right});
        float rr=Math.Max(10f,(float)(step*.37));
        var ring=new RectangleF(a.X-rr,a.Y-rr,rr*2,rr*2);
        using(var edge=new Pen(Color.FromArgb(0,45,35),4f)) g.DrawEllipse(edge,ring);
        using(var pen=new Pen(accent,2.4f)) {
            pen.DashPattern=new float[]{3.2f,2.4f};pen.DashCap=DashCap.Round;
            g.DrawEllipse(pen,ring);
        }
        using(var dot=new SolidBrush(Color.FromArgb(235,accent))) g.FillEllipse(dot,a.X-3.5f,a.Y-3.5f,7,7);
    }
    public Bitmap Snapshot() {
        var bmp=new Bitmap(Math.Max(1,Width),Math.Max(1,Height),PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(bmp)){g.Clear(Color.Transparent);Draw(g);}
        return bmp;
    }
    void RenderLayered() {
        if(!IsHandleCreated||Width<=0||Height<=0)return;
        using(var bmp=new Bitmap(Width,Height,PixelFormat.Format32bppArgb)) {
            using(var g=Graphics.FromImage(bmp)){g.Clear(Color.Transparent);Draw(g);}
            IntPtr screen=GetDC(IntPtr.Zero);
            IntPtr mem=CreateCompatibleDC(screen);
            IntPtr hb=bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old=SelectObject(mem,hb);
            var size=new SIZE{X=Width,Y=Height};
            var src=new POINT{X=0,Y=0};
            var dst=new POINT{X=Left,Y=Top};
            var blend=new BLENDFUNCTION{BlendOp=0,BlendFlags=0,SourceConstantAlpha=255,AlphaFormat=1};
            UpdateLayeredWindow(Handle,screen,ref dst,ref size,mem,ref src,0,ref blend,2);
            SelectObject(mem,old);DeleteObject(hb);DeleteDC(mem);ReleaseDC(IntPtr.Zero,screen);
        }
    }
}

sealed class Pixels {
    byte[] bytes; int stride;
    public int W,H;
    public Pixels(Bitmap image) {
        W=image.Width; H=image.Height;
        var data=image.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try {stride=data.Stride; bytes=new byte[stride*H]; Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}
        finally {image.UnlockBits(data);}
    }
    int Index(int x,int y){return y*stride+4*x;}
    public int Rgb(int x,int y){int i=Index(x,y);return bytes[i+2]<<16|bytes[i+1]<<8|bytes[i];}
    public int Green(int x,int y){return bytes[Index(x,y)+1];}
    public int ChessInk(int x,int y){
        int i=Index(x,y),r=bytes[i+2],g=bytes[i+1],b=bytes[i];
        if(r>90&&r>g*1.6&&r>b*1.6)return 1;
        if(Math.Max(r,Math.Max(g,b))<115)return -1;
        return 0;
    }
    public int Kind(int x,int y) {
        int i=Index(x,y),b=bytes[i],g=bytes[i+1],r=bytes[i+2];
        if(g>60 && g>r+18 && g>b+14)return 0;
        if(Math.Max(r,Math.Max(b,g))<138) return 1;
        if(r>156 && g>123 && r>b+34 && r>=g && g>b+12) return 0;
        int brightness=(r+2*g+b)/4,chroma=Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b));
        if(brightness>=143 && chroma<=42)return 2;
        return 3;
    }
}

struct Axis {public int start; public double step,quality;}
static class Vision {
    public static Axis Locate(Pixels p,bool horizontalCoordinate,int lines) {
        int length=horizontalCoordinate?p.W:p.H, cross=horizontalCoordinate?p.H:p.W;
        int[] scores=new int[length];
        int offset=Math.Max(2,p.W/155);
        for(int a=offset;a<length-offset;a++) {
            for(int b=3;b<cross-3;b+=4) {
                int x=horizontalCoordinate?a:b,y=horizontalCoordinate?b:a;
                int dx=horizontalCoordinate?offset:0,dy=horizontalCoordinate?0:offset;
                if(p.Kind(x-dx,y-dy)!=0 || p.Kind(x+dx,y+dy)!=0)continue;
                int light=Math.Min(p.Green(x-dx,y-dy),p.Green(x+dx,y+dy));
                if(light-p.Green(x,y)>12)scores[a]++;
            }
        }
        Axis best=new Axis();
        int shortSide=Math.Min(p.W,p.H);
        int maxSpan=!horizontalCoordinate && lines==10?Math.Min(length-2,(int)(shortSide*1.2)):shortSide;
        for(int span=(int)(shortSide*.53);span<maxSpan;span++){
            double step=span/(double)(lines-1);
            for(int start=1;start+span<length-1;start++){
                if(Math.Max(scores[start],scores[start+1])<3 && Math.Max(scores[start+span],scores[start+span-1])<3)continue;
                double sum=0;
                for(int k=0;k<lines;k++){
                    int i=start+(int)Math.Round(k*step);
                    sum+=Math.Max(scores[i],.78*Math.Max(scores[i-1],scores[i+1]));
                }
                int before=start-(int)Math.Round(step),after=start+span+(int)Math.Round(step);
                if(before>=0)sum-=2*scores[before];
                if(after<length)sum-=2*scores[after];
                double quality=sum/(lines*Math.Sqrt(span));
                if(quality>best.quality)best=new Axis{start=start,step=step,quality=quality};
            }
        }
        return best;
    }
    public static int[,] Read(Pixels p,Axis x,Axis y,int n){
        int[,] board=new int[n,n];
        int near=Math.Max(1,(int)Math.Round(x.step*.12)),far=Math.Max(near+1,(int)Math.Round(x.step*.22));
        int[] offsets={-far,-near,near,far};
        for(int i=0;i<n;i++)for(int j=0;j<n;j++){
            int cx=x.start+(int)Math.Round(i*x.step),cy=y.start+(int)Math.Round(j*y.step);
            int[] votes=new int[4];
            foreach(int dx in offsets)foreach(int dy in offsets){
                if(cx+dx<0 || cy+dy<0 || cx+dx>=p.W || cy+dy>=p.H)continue;
                votes[p.Kind(cx+dx,cy+dy)]++;
            }
            int count=votes[0]+votes[1]+votes[2]+votes[3];
            int kind=Array.FindIndex(votes,v=>count>=4 && v*5>=count*3);
            if(kind<0 || kind==3)return null;
            board[i,j]=kind;
        }
        return board;
    }
}

static class Play {
    static int[][] directions={new[]{1,0},new[]{0,1},new[]{1,1},new[]{1,-1}};
    static int At(int[,] b,int x,int y){return x<0||y<0||x>=b.GetLength(0)||y>=b.GetLength(1)?-1:b[x,y];}
    static int Score(int[,] b,int x,int y,int side){
        int total=0;
        foreach(var d in directions){
            int best=0,winningEnds=0;
            for(int start=-4;start<=0;start++){
                int stones=0;
                for(int k=start;k<start+5;k++){
                    int v=k==0?side:At(b,x+k*d[0],y+k*d[1]);
                    if(v!=0 && v!=side){stones=-1;break;}
                    if(v==side)stones++;
                }
                if(stones==5)return 1000000;
                if(stones==4)winningEnds++;
                if(stones>0)best=Math.Max(best,new[]{0,1,12,120,3200}[stones]);
            }
            if(winningEnds>=2)best+=12000;
            total+=best;
        }
        return total;
    }
    public static Point Choose(int[,] b,int side){
        double top=-1; Point result=Point.Empty;
        for(int x=0;x<b.GetLength(0);x++)for(int y=0;y<b.GetLength(1);y++){
            if(b[x,y]!=0)continue;
            int attack=Score(b,x,y,side),defend=Score(b,x,y,3-side);
            double score=(attack==1000000?4e6:0)+(defend==1000000?2e6:0)+attack+defend*.91+
                (14-Math.Abs(x-b.GetLength(0)/2)-Math.Abs(y-b.GetLength(1)/2))*.01;
            if(score>top){top=score;result=new Point(x,y);}
        }
        return result;
    }
    public static bool Finished(int[,] b){
        for(int x=0;x<b.GetLength(0);x++)for(int y=0;y<b.GetLength(1);y++)if(b[x,y]!=0)
            foreach(var d in directions){
                int k=1;
                while(k<5 && At(b,x+k*d[0],y+k*d[1])==b[x,y])k++;
                if(k==5)return true;
            }
        return false;
    }
}

static class Reversi {
    static bool Inside(int x,int y){return x>=0 && y>=0 && x<8 && y<8;}
    public static int Flips(int[,] b,int x,int y,int side){
        if(b[x,y]!=0)return 0;
        int count=0;
        for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){
            if(dx==0 && dy==0)continue;
            int i=x+dx,j=y+dy,line=0;
            while(Inside(i,j) && b[i,j]==3-side){line++;i+=dx;j+=dy;}
            if(Inside(i,j) && b[i,j]==side)count+=line;
        }
        return count;
    }
    public static Point Choose(int[,] b,int side){
        Point move=new Point(-1,-1); int best=int.MinValue;
        for(int x=0;x<8;x++)for(int y=0;y<8;y++){
            int score=Flips(b,x,y,side);
            if(score==0)continue;
            bool edgeX=x==0||x==7,edgeY=y==0||y==7;
            if(edgeX&&edgeY)score+=100;
            else if(edgeX||edgeY)score+=8;
            int cx=x<4?0:7,cy=y<4?0:7;
            if(b[cx,cy]==0 && Math.Abs(x-cx)<=1 && Math.Abs(y-cy)<=1 && !(edgeX&&edgeY))score-=25;
            if(score>best){best=score;move=new Point(x,y);}
        }
        return move;
    }
}

static class Bearings {
    public static Point[] FromMove(int[,] board,Point move,int side,bool reversi){
        var rays=new System.Collections.Generic.List<Point>();
        int longest=0,n=board.GetLength(0);
        for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){
            if(dx==0 && dy==0)continue;
            int x=move.X+dx,y=move.Y+dy,count=0;
            int colour=reversi?3-side:(x>=0 && y>=0 && x<n && y<n?board[x,y]:0);
            if(colour==0)continue;
            while(x>=0 && y>=0 && x<n && y<n && board[x,y]==colour){count++;x+=dx;y+=dy;}
            if(count==0)continue;
            if(reversi){
                if(x<0||y<0||x>=n||y>=n||board[x,y]!=side)continue;
            }else{
                if(count<longest)continue;
                if(count>longest){rays.Clear();longest=count;}
            }
            rays.Add(new Point(dx,dy));
        }
        return rays.ToArray();
    }
}

sealed class Assistant : ApplicationContext {
    readonly Marker marker=new Marker();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly System.Windows.Forms.Timer autoTimer=new System.Windows.Forms.Timer();
    readonly TemporalBoardFusion videoFusion=new TemporalBoardFusion();
    readonly System.Windows.Forms.Timer firstHintTimer=new System.Windows.Forms.Timer();
    bool firstHintPending,firstHintFallbackStarted; DateTime firstHintStart; int[,] firstHintBoard; long calibrationToHintMs;
    Axis x,y; Size previousSize; bool paused,reversi;
    const string Auto="自动识别",Gomoku="五子棋",Othello="黑白棋",Go="围棋",Chess="中国象棋",Cards="经典斗地主";
    readonly LandlordAssistant cards=new LandlordAssistant();
    string selection=Auto,kind="",seedFen=Xiangqi.Initial;
    int forcedSide,seedTurn=1;
    bool puzzle,applyPuzzleTurn,clickedSide;
    int firstTurn;
    int[,] lastChessColours;
    readonly object analysisLock=new object();
    readonly HintPanel panel=new HintPanel();
    readonly Trajectory trajectory=new Trajectory();
    readonly Marker[] ranked=new Marker[4];
    Analysis analysis;
    string analysisKey="",analysisError="";
    bool workerRunning,uciFailed;
    Request pending;
    EngineSettings engineSettings=EngineSettings.Load();
    UciEngine uci;
    string gpuName="";
    HomeWindow home;
    bool showHome;
    ToolStripMenuItem gamesMenu, pauseItem;

    // Resident ONNX auto-tracking state (no F8/F9, zero Python subprocesses).
    BoardProfile profile;
    readonly XiangqiTracker tracker=new XiangqiTracker();
    SynchronizationContext uiContext;
    volatile bool autoBusy, modalBusy;
    bool lowConfidencePaused;
    int autoGen;
    byte[] lastFrameSample;
    byte[] settledFrameSample;
    bool hasSettledReliable;
    Point lastScreenOrigin;
    PointF lastTl, lastTr, lastBl, lastBr;
    bool lastRedAtTop;
    double lastOnnxMinConf, lastOnnxMeanConf;
    long lastOnnxMs;
    string lastOnnxNote="";

    sealed class Request {public int[,] Board;public int Side;public string Fen;}

    void HideHints(){marker.Hide();source.Hide();trajectory.Hide();panel.HidePanel();for(int i=0;i<ranked.Length;i++)if(ranked[i]!=null)ranked[i].Hide();}
    void ClearAnalysis(){
        lock(analysisLock){analysis=null;analysisKey="";pending=null;analysisError="";}
        HideHints();
    }

    void DetectGpu(){
        try{
            var psi=new System.Diagnostics.ProcessStartInfo("nvidia-smi","--query-gpu=name --format=csv,noheader");
            psi.UseShellExecute=false;psi.CreateNoWindow=true;psi.RedirectStandardOutput=true;
            using(var p=System.Diagnostics.Process.Start(psi)){
                string line=p.StandardOutput.ReadLine();p.WaitForExit(2500);
                if(line!=null&&line.Trim().Length>0)gpuName=line.Trim();
            }
        }catch{}
    }

    void RequestAnalysis(int[,] board,int side){
        string reason;
        if(!ChessRecognizer.ValidateCanonicalBoard(board,out reason)||!ChessRecognizer.ValidateTurnConsistency(board,side,out reason)){
            ClearAnalysis();
            WaitFor("局面校验未通过，已禁止出提示："+reason);
            return;
        }
        var legal=ChessEngine.LegalMoves(board,side);
        if(legal.Count==0){
            ClearAnalysis();
            WaitFor("象棋 · 无合法走法（已分胜负）");
            return;
        }
        string fen=Xiangqi.ToFen(board,side);bool start=false;
        lock(analysisLock){
            if(fen==analysisKey)return;
            analysisKey=fen;analysis=null;analysisError="";
            pending=new Request{Board=(int[,])board.Clone(),Side=side,Fen=fen};
            if(!workerRunning){workerRunning=true;start=true;}
        }
        HideHints();
        if(start){var worker=new Thread(WorkerLoop);worker.IsBackground=true;worker.Name="chess-analysis";worker.Start();}
    }

    static bool AllCandidatesLegal(int[,] board,int side,Analysis res){
        if(res==null||res.Candidates.Count==0)return false;
        var legal=ChessEngine.LegalMoves(board,side);
        foreach(var c in res.Candidates){
            if(Math.Sign(board[c.Move.from.X,c.Move.from.Y])!=side)return false;
            if(!ChessEngine.Contains(legal,c.Move)||!ChessEngine.LegalMove(board,c.Move,side))return false;
        }
        return true;
    }

    void WorkerLoop(){
        while(true){
            Request request;
            lock(analysisLock){request=pending;pending=null;}
            if(request==null){lock(analysisLock){workerRunning=false;}return;}
            Analysis result=null;string error="";
            try{
                string reason;
                if(!ChessRecognizer.ValidateCanonicalBoard(request.Board,out reason)||
                   !ChessRecognizer.ValidateTurnConsistency(request.Board,request.Side,out reason)){
                    error=reason;
                }else{
                    var legal=ChessEngine.LegalMoves(request.Board,request.Side);
                    if(legal.Count>0){
                        if(engineSettings.Enabled&&!uciFailed){
                            if(uci==null)uci=new UciEngine(engineSettings);
                            if(uci.IsWarmedUp){
                                result=uci.Analyze(request.Fen,engineSettings.ThinkMs,engineSettings.MultiPv);
                                if(result==null){
                                    uciFailed=true;error="外部引擎超时/失败，已切回内置搜索";
                                    try{uci.Dispose();}catch{}uci=null;
                                }else if(!AllCandidatesLegal(request.Board,request.Side,result)){
                                    error="外部引擎着法不合法，已回退内置搜索";
                                    result=null;
                                }
                            }else{
                                // Keep first move < 2s while px0 finishes loading VRAM in background.
                                uci.WarmupAsync();
                            }
                        }
                        if(result==null){
                            result=ChessEngine.Analyze(request.Board,request.Side,420,engineSettings.MultiPv);
                            if(!AllCandidatesLegal(request.Board,request.Side,result))result=null;
                        }
                        if(result!=null&&request.Side!=0){
                            foreach(var c in result.Candidates)c.Text=ChessEngine.Text(request.Board,c.Move,request.Side);
                        }
                    }
                }
            }catch(Exception ex){error=ex.Message;}
            lock(analysisLock){if(request.Fen==analysisKey){analysis=result;analysisError=error;}}
            Log.Info("analysis "+(result==null?"none":"ok")+" side="+request.Side+" fen="+request.Fen+(string.IsNullOrEmpty(error)?"":" error="+error));
        }
    }

    void StartPuzzle(int mine,int next){
        puzzle=true;forcedSide=mine;firstTurn=next;applyPuzzleTurn=true;
        goCache=null;ClearAnalysis();
    }
    void UsePuzzleTurn(){
        if(!puzzle||!applyPuzzleTurn)return;
        turn=firstTurn;applyPuzzleTurn=false;goCache=null;ClearAnalysis();
    }

    readonly Marker source=new Marker();
    int[,] chessBoard,ko,goCache;
    readonly GoEngine goEngine=new GoEngine();
    HotkeyWindow hotkey;string hotkeyText="F9";
    bool goThinking; int goGen; int[,] goThinkingBoard; int goThinkingSide; string goThinkingNote=""; DateTime goThinkingStart; DateTime autoBusyStart;
    int cachedSide;Point cachedGo;
    IntPtr pinned;

    static string Detect(string name){
        if(name.Contains("斗地主")||name.Contains("鬥地主")||name.Contains("doudizhu"))return Cards;
        if(name.Contains("象棋")&&!name.Contains("国际象棋")||name.Contains("xiangqi"))return Chess;
        if(name.Contains("围棋")||name.Contains("圍棋")||name.Contains("baduk")||name.Contains("weiqi")||name=="go"||name.Contains("online-go.com"))return Go;
        if(name.Contains("黑白棋")||name.Contains("奥赛罗")||name.Contains("reversi")||name.Contains("othello"))return Othello;
        if(name.Contains("五子棋")||name.Contains("gomoku"))return Gomoku;
        return "";
    }

    IntPtr game; int cells,player,turn;
    int[,] last;
    DateTime clicked,scanned;
    Point clickedAt;
    bool held;
    readonly System.Windows.Forms.Timer mouse=new System.Windows.Forms.Timer();

    void SampleClick(){
        bool down=(Native.GetAsyncKeyState(1)&0x8000)!=0;
        if(!paused && down && !held && game!=IntPtr.Zero && game==Native.GetForegroundWindow()){
            Native.GetCursorPos(out clickedAt);clicked=DateTime.UtcNow;
        }
        held=down;
    }

    static double CaptureScale(string type,int width){return Math.Min(1,(type==Chess?1280.0:480.0)/width);}
    DateTime jjLocated;

    void Reset(){
        Interlocked.Increment(ref autoGen);
        tracker.Reset();
        lowConfidencePaused=false;
        lastFrameSample=null;
        settledFrameSample=null;
        hasSettledReliable=false;
        jjLocated=DateTime.MinValue;
        videoFusion.Reset();
        cards.Reset();
        previousSize=Size.Empty; last=null;player=turn=0;clicked=scanned=DateTime.MinValue;marker.Hide();
        source.Hide();chessBoard=ko=goCache=lastChessColours=null;clickedSide=false;applyPuzzleTurn=puzzle;
        ClearAnalysis();
    }

    bool Locate(Pixels pixels){
        double best=0;
        foreach(int n in reversi?new[]{8}:kind==Go?new[]{9,13,19}:kind==Chess?new[]{9}:new[]{15,19,13}){
            int lines=reversi?n+1:n;
            var a=Vision.Locate(pixels,true,lines);var b=Vision.Locate(pixels,false,kind==Chess?10:lines);
            if(Math.Abs(a.step-b.step)>Math.Max(1,kind==Chess?a.step*.13:1) || Math.Min(a.quality,b.quality)<.75)continue;
            double score=Math.Min(a.quality,b.quality)*Math.Sqrt(lines);
            if(score<=best)continue;
            if(reversi){a.start+=(int)Math.Round(a.step/2);b.start+=(int)Math.Round(b.step/2);}
            best=score;cells=n;x=a;y=b;
        }
        return best>0;
    }

    int Badge(Pixels p){
        int cy=y.start-(int)Math.Round(3.55*y.step);
        int left=x.start+(int)Math.Round(3.9*x.step),right=x.start+(int)Math.Round(12*x.step);
        if(cy<3 || cy+2>=p.H || right+2>=p.W || left<3)return 0;
        int[] votes=new int[3];
        for(int dx=-2;dx<=2;dx++)for(int dy=-2;dy<=2;dy++){
            int a=p.Kind(left+dx,cy+dy),b=p.Kind(right+dx,cy+dy);
            if((a==1||a==2) && b==3-a)votes[a]++;
        }
        return votes[1]>=15?1:votes[2]>=15?2:0;
    }

    void Observe(int[,] board,Point origin,double scale){
        if(last==null || last.GetLength(0)!=cells){player=turn=0;clickedSide=false;last=board;return;}
        int added=0,removed=0;Point move=Point.Empty;
        for(int i=0;i<cells;i++)for(int j=0;j<cells;j++){
            if(last[i,j]==0 && board[i,j]!=0){added++;move=new Point(i,j);}
            if(last[i,j]!=0 && board[i,j]==0)removed++;
        }
        if((removed>0 && !(kind==Go&&added==1)) || added>1){turn=player=0;clickedSide=false;ko=null;clicked=DateTime.MinValue;}
        else if(added==1){
            if(kind==Go)ko=last;
            int colour=board[move.X,move.Y]; turn=3-colour;
            double dx=(clickedAt.X-origin.X)*scale-x.start-move.X*x.step;
            double dy=(clickedAt.Y-origin.Y)*scale-y.start-move.Y*y.step;
            if((DateTime.UtcNow-clicked).TotalSeconds<1.6 && Math.Abs(dx)<.46*x.step && Math.Abs(dy)<.46*y.step){player=colour;clickedSide=true;}
            clicked=DateTime.MinValue;
        }
        last=board;
    }

    void ImportChess(){
        using(var dialog=new Form()){
            dialog.Text="中国象棋 · 导入局面";dialog.ClientSize=new Size(540,105);
            dialog.StartPosition=FormStartPosition.CenterScreen;dialog.TopMost=true;
            var label=new Label{Text="输入象棋 FEN，布局后加 w（红走）或 b（黑走）",AutoSize=true,Left=10,Top=10};
            var input=new TextBox{Left=10,Top=35,Width=520,Text=seedFen+" "+(seedTurn==1?"w":"b")};
            var ok=new Button{Text="导入",Top=68,Left=450,DialogResult=DialogResult.OK};
            dialog.Controls.AddRange(new Control[]{label,input,ok});dialog.AcceptButton=ok;
            if(dialog.ShowDialog()!=DialogResult.OK)return;
            var parts=input.Text.Trim().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            try{
                if(parts.Length<2 || (parts[1]!="w"&&parts[1]!="b"&&parts[1]!="r"))throw new FormatException();
                var parsed=Xiangqi.Parse(parts[0]);
                string reason;
                if(!ChessRecognizer.ValidateCanonicalBoard(parsed,out reason)){MessageBox.Show(reason);return;}
                seedFen=parts[0];seedTurn=parts[1]=="b"?2:1;
                chessBoard=null;ClearAnalysis();source.Hide();marker.Hide();
            }catch(FormatException){MessageBox.Show("局面格式有误。请检查十行布局、双方将帅和行棋方。");}
        }
    }

    void EditChess(){
        int[,] preview=tracker.LastBoard??chessBoard;
        bool previewFlip=tracker.LastBoard!=null?tracker.RedAtTop:false;
        int curTurn=tracker.LastBoard!=null?(tracker.Turn==-1?2:1):turn;
        using(var editor=new EndgameEditor(lastChessColours,preview,previewFlip,curTurn)){
            if(editor.ShowDialog()!=DialogResult.OK)return;
            seedFen=editor.Position;seedTurn=editor.ToPlay;
            var parsed=Xiangqi.Parse(seedFen);
            tracker.ApplyManualCorrection(parsed,previewFlip,editor.MySide==2?-1:1,seedTurn==2?-1:1);
            lowConfidencePaused=false;
            chessBoard=null;ClearAnalysis();
            StartPuzzle(editor.MySide,seedTurn);
        }
    }

    public static int[,] ReadChessColours(Pixels p,Axis x,Axis y){
        int[,] colours=new int[9,10];int radius=Math.Max(3,(int)(Math.Min(x.step,y.step)*.28));
        int gutter=Math.Max(2,(int)Math.Round(Math.Min(x.step,y.step)*.05));
        for(int i=0;i<9;i++)for(int j=0;j<10;j++){
            int cx=x.start+(int)Math.Round(i*x.step),cy=y.start+(int)Math.Round(j*y.step);
            if(cx-radius<0||cy-radius<0||cx+radius>=p.W||cy+radius>=p.H)return null;
            bool palace=i>=3&&i<=5&&(j<=2||j>=7);
            int red=0,dark=0,samples=0;
            for(int dx=-radius;dx<=radius;dx++)for(int dy=-radius;dy<=radius;dy++){
                if(Math.Abs(dx)<=1||Math.Abs(dy)<=1||dx*dx+dy*dy>radius*radius)continue;
                if(palace&&Math.Abs(Math.Abs(dx)-Math.Abs(dy))<=gutter)continue;
                int ink=p.ChessInk(cx+dx,cy+dy);samples++;
                if(ink==1)red++;else if(ink==-1)dark++;
            }
            colours[i,j]=red>Math.Max(2,samples*.075)?1:dark>Math.Max(2,samples*.09)?-1:0;
        }
        return colours;
    }
    void RenderQuadChessAnalysis(Analysis a,int[,] board,int side,Point origin,PointF tl,PointF tr,PointF bl,PointF br,bool redTop){
        if(a==null||a.Candidates.Count==0||board==null)return;
        string expectedFen=Xiangqi.ToFen(board,side);
        lock(analysisLock){
            if(analysisKey!=expectedFen)return;
        }
        if(!AllCandidatesLegal(board,side,a)){
            ClearAnalysis();
            WaitFor("检测到非法候选走法，已拦截");
            return;
        }
        var best=a.Candidates[0];
        PointF sf=ChessRecognizer.CellToImagePoint(tl,tr,bl,br,redTop,best.Move.from);
        PointF ef=ChessRecognizer.CellToImagePoint(tl,tr,bl,br,redTop,best.Move.to);
        double step=ChessRecognizer.ApproxCellStep(tl,tr,bl,br);
        Point start=new Point(origin.X+(int)Math.Round(sf.X),origin.Y+(int)Math.Round(sf.Y));
        Point end=new Point(origin.X+(int)Math.Round(ef.X),origin.Y+(int)Math.Round(ef.Y));
        source.Hide();
        trajectory.Place(start,end,step);
        marker.Place(end,step,new Point[0]);
        int used=1;
        for(int i=1;i<a.Candidates.Count&&i<=4;i++){
            PointF rf=ChessRecognizer.CellToImagePoint(tl,tr,bl,br,redTop,a.Candidates[i].Move.to);
            Point rp=new Point(origin.X+(int)Math.Round(rf.X),origin.Y+(int)Math.Round(rf.Y));
            ranked[i-1].PlaceRank(rp,step,i+1);used++;
        }
        for(int i=used-1;i<ranked.Length;i++)ranked[i].Hide();

        PointF c0=ChessRecognizer.CellToImagePoint(tl,tr,bl,br,redTop,new Point(0,0));
        PointF c1=ChessRecognizer.CellToImagePoint(tl,tr,bl,br,redTop,new Point(8,9));
        var boardRect=Rectangle.FromLTRB(
            origin.X+(int)Math.Round(Math.Min(c0.X,c1.X)),
            origin.Y+(int)Math.Round(Math.Min(c0.Y,c1.Y)),
            origin.X+(int)Math.Round(Math.Max(c0.X,c1.X)),
            origin.Y+(int)Math.Round(Math.Max(c0.Y,c1.Y)));
        string note;lock(analysisLock)note=analysisError;
        panel.ShowAnalysis(a,boardRect,side==1?"红方":"黑方",gpuName,note);
        tray.Text="中国象棋 · "+(side==1?"红方":"黑方")+" · "+best.Text+" "+(best.Probability*100).ToString("0")+"%";
    }

    static Icon LoadAppIcon(){
        try{var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);if(icon!=null)return icon;}
        catch{}
        return SystemIcons.Information;
    }

    public Assistant() : this(false) {}
    public Assistant(bool startWithHome){
        showHome=startWithHome;
        for(int i=0;i<ranked.Length;i++)ranked[i]=new Marker();
        var gpuProbe=new Thread(DetectGpu);gpuProbe.IsBackground=true;gpuProbe.Start();

        var menu=new ContextMenuStrip();
        menu.Items.Add("打开主页面",null,(s,e)=>ShowHome());
        menu.Items.Add("可视化框选校准棋盘…",null,(s,e)=>OpenVisualCalibration());
        menu.Items.Add(new ToolStripSeparator());
        var games=new ToolStripMenuItem("棋种");menu.Items.Add(games);
        foreach(string option in new[]{Auto,Gomoku,Othello,Go,Chess,Cards}){
            string choice=option;var item=new ToolStripMenuItem(choice);games.DropDownItems.Add(item);item.Checked=choice==Auto;
            item.Click+=(s,e)=>SelectGame(choice);
        }
        gamesMenu=games;
        var sides=new ToolStripMenuItem("我的执子方");menu.Items.Add(sides);
        foreach(string label in new[]{"自动判断（下方为我方）","先手方（象棋红方，其他黑方）","后手方（象棋黑方，其他白方）"}){
            int id=sides.DropDownItems.Count;var item=new ToolStripMenuItem(label);sides.DropDownItems.Add(item);
            item.Click+=(s,e)=>{
                forcedSide=id;
                if(profile!=null){profile.SideMode=id;try{profile.Save();}catch{}}
                Reset();
            };
        }
        sides.DropDownOpening+=(s,e)=>{for(int i=0;i<sides.DropDownItems.Count;i++)((ToolStripMenuItem)sides.DropDownItems[i]).Checked=i==forcedSide;};

        var puzzleMenu=new ToolStripMenuItem("残局与回合修正");menu.Items.Add(puzzleMenu);
        foreach(int mine in new[]{1,2}){
            var sideMenu=new ToolStripMenuItem(mine==1?"我执黑（象棋红方）":"我执白（象棋黑方）");
            puzzleMenu.DropDownItems.Add(sideMenu);
            int chosen=mine;
            sideMenu.DropDownItems.Add("现在我走",null,(s,e)=>StartPuzzle(chosen,chosen));
            sideMenu.DropDownItems.Add("现在对手走",null,(s,e)=>StartPuzzle(chosen,3-chosen));
        }
        puzzleMenu.DropDownItems.Add("象棋 · 按屏幕标注残局…",null,(s,e)=>EditChess());
        puzzleMenu.DropDownItems.Add("象棋 · 导入当前局面（FEN）",null,(s,e)=>ImportChess());
        puzzleMenu.DropDownItems.Add("退出残局指挥，恢复自动跟踪",null,(s,e)=>{puzzle=applyPuzzleTurn=false;Reset();});

        menu.Items.Add("经典斗地主 · 校正当前回合参数",null,(s,e)=>cards.Edit());
        var aiMenu=new ToolStripMenuItem("AI 分析");menu.Items.Add(aiMenu);
        aiMenu.DropDownItems.Add("重新加载外部引擎",null,(s,e)=>ReloadEngine());
        aiMenu.DropDownItems.Add("打开引擎文件夹",null,(s,e)=>OpenEngineFolder());
        pauseItem=menu.Items.Add("开始/暂停提示（F9）") as ToolStripMenuItem;
        pauseItem.Click+=(s,e)=>TogglePause();
        menu.Items.Add("重新识别当前棋盘",null,(s,e)=>RetryRecognition());
        menu.Items.Add("打开日志文件",null,(s,e)=>OpenLogFile());
        menu.Items.Add("打开日志文件夹",null,(s,e)=>OpenLogFolder());
        menu.Items.Add("识别失败 · 强制重启助手",null,(s,e)=>ForceRestart());
        menu.Items.Add("退出助手",null,(s,e)=>ExitAssistant());

        tray.Icon=LoadAppIcon();tray.ContextMenuStrip=menu;tray.Visible=true;
        tray.DoubleClick+=(s,e)=>ShowHome();
        tray.Text="黑棋落点助手";
        if(showHome){
            hotkey=new HotkeyWindow();
            hotkey.Pressed+=(s,e)=>{
                bool wasPaused=paused;
                TogglePause();
                if(wasPaused){RetryRecognition();}
                Log.Info("hotkey "+hotkeyText+" pressed; paused="+paused);
            };
            bool registered=hotkey.Register(0x78,0x4000); // F9, no modifiers, no repeat
            hotkeyText="F9";
            if(!registered){
                registered=hotkey.Register(0x53,0x0003); // Ctrl+Alt+S fallback
                hotkeyText="Ctrl+Alt+S";
            }
            if(registered){
                Log.Info("global hotkey registered: "+hotkeyText);
                if(pauseItem!=null)pauseItem.Text="开始/暂停提示（"+hotkeyText+"）";
            }else{
                hotkeyText="未注册";
                Log.Warn("global hotkey registration failed");
                tray.ShowBalloonTip(3200,"快捷键不可用","F9 与 Ctrl+Alt+S 都被占用，请从托盘菜单开始。",ToolTipIcon.Warning);
            }
        }

        profile=BoardProfile.Load();Log.Info(profile==null?"profile: none (calibration required)":"profile loaded: "+profile.Cells+"x"+profile.Rows+" "+profile.WindowTitle);
        if(profile!=null){
            selection=profile.Game;
            cells=profile.Cells;
            forcedSide=profile.SideMode;
            if(gamesMenu!=null)foreach(ToolStripMenuItem it in gamesMenu.DropDownItems)it.Checked=it.Text==selection;
        }

        // Warm up resident C# ONNX Runtime + optional external UCI engine in background.
        var warmupThread=new Thread(delegate(){
            try{ChessRecognizer.Instance.Warmup();}catch{}
            try{if(engineSettings.Enabled){if(uci==null)uci=new UciEngine(engineSettings);uci.WarmupAsync();}}catch{}
        });
        warmupThread.IsBackground=true;warmupThread.Name="onnx-warmup";warmupThread.Start();
        var goWarm=new Thread(delegate(){try{goEngine.Warmup();}catch{}});goWarm.IsBackground=true;goWarm.Name="go-warmup";goWarm.Start();

        mouse.Interval=30;mouse.Tick+=(s,e)=>SampleClick();mouse.Start();
        timer.Interval=450;timer.Tick+=(s,e)=>Tick();timer.Start();
        autoTimer.Interval=120;autoTimer.Tick+=(s,e)=>AutoChessTick();autoTimer.Start();
        firstHintTimer.Interval=200;firstHintTimer.Tick+=(s,e)=>FirstHintTick();

        if(showHome){
            var first=new System.Windows.Forms.Timer{Interval=250};
            first.Tick+=(s,e)=>{
                first.Stop();first.Dispose();
                ShowHome();
                if(profile==null){
                    OpenVisualCalibration();
                }
            };
            first.Start();
        }
    }

    internal void OpenVisualCalibration(){
        if(modalBusy)return;
        modalBusy=true;
        HideHints();
        Log.Info("visual calibration open");
        bool restoreHome=home!=null&&home.Visible;
        bool calibrated=false;
        if(restoreHome&&home!=null)home.Hide();
        try{
            using(var dlg=new BoardCalibrationForm(profile)){
                dlg.TopMost=true;
                if(dlg.ShowDialog()==DialogResult.OK && dlg.ResultProfile!=null){
                    profile=dlg.ResultProfile;
                    selection=profile.Game;
                    cells=profile.Cells;
                    forcedSide=profile.SideMode;
                    pinned=IntPtr.Zero;
                    Reset();
                    if(gamesMenu!=null)foreach(ToolStripMenuItem it in gamesMenu.DropDownItems)it.Checked=it.Text==selection;
                    if(dlg.InitialRecognition!=null && dlg.InitialRecognition.IsReliable){
                        var init=dlg.InitialRecognition;
                        lastOnnxMinConf=init.MinConfidence;
                        lastOnnxMeanConf=init.MeanConfidence;
                        lastOnnxMs=init.ElapsedMs;
                        lastOnnxNote="校准预览通过";
                        tracker.Update(init.CanonicalBoard,init.RedAtTop,profile.SideMode,profile.InitialTurn);
                        hasSettledReliable=true;
                        if(tracker.Turn==tracker.MySide){
                            RequestAnalysis(init.CanonicalBoard,tracker.MySide);
                        }
                    }
                    tray.ShowBalloonTip(2000,"校准完成","已保存棋盘位置，对局变化将全自动识别并提示。",ToolTipIcon.Info);
                    if(home!=null)home.RefreshState();
                }
            }
        }catch(Exception ex){
            tray.ShowBalloonTip(2600,"框选校准失败",ex.Message,ToolTipIcon.Warning);
        }finally{
            modalBusy=false;
            if(!calibrated&&restoreHome&&home!=null&&!home.IsDisposed){
                home.Show();home.BringToFront();home.Activate();
            }else if(calibrated&&home!=null&&!home.IsDisposed){
                home.Hide();
            }
        }
    }

    void StartFirstHint(int[,] board){
        if(board==null||profile==null||tracker.MySide==0)return;
        firstHintBoard=(int[,])board.Clone();
        firstHintStart=DateTime.UtcNow;
        firstHintPending=true;
        firstHintFallbackStarted=false;
        firstHintTimer.Start();
        RequestAnalysis(firstHintBoard,tracker.MySide);
    }
    void FirstHintTick(){
        if(!firstHintPending){firstHintTimer.Stop();return;}
        double elapsed=(DateTime.UtcNow-firstHintStart).TotalSeconds;
        string fen=Xiangqi.ToFen(firstHintBoard,tracker.MySide);
        Analysis cur;
        lock(analysisLock){cur=fen==analysisKey?analysis:null;}
        if(cur!=null&&cur.Candidates.Count>0){PublishFirstHint(cur);return;}
        // Hard budget: if the external engine is still warming up, fall back to
        // the built-in search before the 30 s deadline instead of showing nothing.
        if(elapsed>=24&&!firstHintFallbackStarted){
            firstHintFallbackStarted=true;
            Analysis fallback=ChessEngine.Analyze(firstHintBoard,tracker.MySide,420,engineSettings.MultiPv);
            if(fallback!=null&&fallback.Candidates.Count>0){
                lock(analysisLock){analysis=fallback;analysisKey=fen;analysisError="";}
                PublishFirstHint(fallback);
            }
        }
        if(elapsed>=29.5){
            firstHintPending=false;firstHintTimer.Stop();
            Log.Warn("first hint deadline missed");
            tray.ShowBalloonTip(2600,"首个提示超时","30 秒内未能完成分析，请重试识别。",ToolTipIcon.Warning);
            if(home!=null)home.RefreshState();
        }
    }
    void PublishFirstHint(Analysis a){
        if(a==null||a.Candidates.Count==0||profile==null||tracker.LastBoard==null)return;
        IntPtr h=ResolveTargetWindow();
        int cw,ch;Point origin=Point.Empty;
        if(profile.IsDesktopRegion){
            var b=Screen.PrimaryScreen.Bounds;origin=b.Location;cw=b.Width;ch=b.Height;
        }else if(h!=IntPtr.Zero){
            Native.RectangleEdges r;
            if(!Native.GetClientRect(h,out r)||r.right<220||r.bottom<220){firstHintPending=false;firstHintTimer.Stop();return;}
            Native.ClientToScreen(h,ref origin);cw=r.right;ch=r.bottom;
        }else{
            firstHintPending=false;firstHintTimer.Stop();return;
        }
        PointF tl,tr,bl,br;
        profile.GetScaledCorners(cw,ch,out tl,out tr,out bl,out br);
        RenderQuadChessAnalysis(a,tracker.LastBoard,tracker.MySide,origin,tl,tr,bl,br,lastRedAtTop);
        firstHintPending=false;firstHintTimer.Stop();
        calibrationToHintMs=(long)(DateTime.UtcNow-firstHintStart).TotalMilliseconds;
        tray.ShowBalloonTip(1400,"首个提示",(calibrationToHintMs/1000.0).ToString("0.0")+" 秒",ToolTipIcon.Info);
        tray.Text="中国象棋 · "+(tracker.MySide==1?"红方":"黑方")+" · 首个提示 "+((double)calibrationToHintMs/1000.0).ToString("0.0")+"s";
        if(home!=null)home.RefreshState();
    }    internal void RetryRecognition(){
        lowConfidencePaused=false;
        lastFrameSample=null;
        settledFrameSample=null;
        ClearAnalysis();
        if(home!=null)home.RefreshState();
    }

    internal void ToggleTurnSide(){
        if(tracker.LastBoard==null)return;
        int nextTurn=tracker.Turn==1?-1:1;
        string reason;
        if(!ChessRecognizer.ValidateTurnConsistency(tracker.LastBoard,nextTurn,out reason)){
            tray.ShowBalloonTip(2200,"无法切换回合",reason,ToolTipIcon.Warning);
            return;
        }
        tracker.ApplyManualCorrection(tracker.LastBoard,tracker.RedAtTop,tracker.MySide,nextTurn);
        ClearAnalysis();
        if(tracker.Turn==tracker.MySide){
            RequestAnalysis(tracker.LastBoard,tracker.MySide);
        }else{
            WaitFor("等待对手走棋");
        }
        if(home!=null)home.RefreshState();
    }

    IntPtr ResolveTargetWindow(){
        if(profile==null||profile.IsDesktopRegion)return IntPtr.Zero;
        if(pinned!=IntPtr.Zero && Native.IsWindow(pinned) && Native.IsWindowVisible(pinned))return pinned;
        IntPtr found=IntPtr.Zero;
        IntPtr partial=IntPtr.Zero;
        Native.EnumWindows(delegate(IntPtr h,IntPtr lp){
            if(!Native.IsWindowVisible(h)||Native.IsIconic(h))return true;
            var sb=new StringBuilder(256);Native.GetWindowText(h,sb,sb.Capacity);
            string title=sb.ToString().Trim();
            if(title.Length==0)return true;
            if(!string.IsNullOrEmpty(profile.WindowTitle)&&title==profile.WindowTitle){found=h;return false;}
            string low=title.ToLowerInvariant();
            if(partial==IntPtr.Zero&&(low.Contains("象棋")||low.Contains("jj")||low.Contains("xiangqi")))partial=h;
            return true;
        },IntPtr.Zero);
        if(found!=IntPtr.Zero)pinned=found;
        else if(partial!=IntPtr.Zero)pinned=partial;
        return pinned;
    }

    bool IsBoardUnoccluded(IntPtr hwnd,Point origin,PointF tl,PointF tr,PointF bl,PointF br){
        if(hwnd==IntPtr.Zero)return true;
        var vs=SystemInformation.VirtualScreen;
        uint self=(uint)Process.GetCurrentProcess().Id;
        int visible=0,total=0;
        for(int gy=0;gy<3;gy++)for(int gx=0;gx<3;gx++){
            float fx=gx/2f,fy=gy/2f;
            PointF pt=new PointF(
                (1-fx)*(1-fy)*tl.X+fx*(1-fy)*tr.X+(1-fx)*fy*bl.X+fx*fy*br.X,
                (1-fx)*(1-fy)*tl.Y+fx*(1-fy)*tr.Y+(1-fx)*fy*bl.Y+fx*fy*br.Y);
            Point sp=new Point(origin.X+(int)Math.Round(pt.X),origin.Y+(int)Math.Round(pt.Y));
            if(sp.X<vs.Left||sp.Y<vs.Top||sp.X>=vs.Right||sp.Y>=vs.Bottom)return false;
            total++;
            IntPtr hit=Native.WindowFromPoint(sp);
            if(hit==IntPtr.Zero)continue;
            uint pid;Native.GetWindowThreadProcessId(hit,out pid);
            if(pid==self){visible++;continue;} // our own click-through overlay
            IntPtr root=Native.GetAncestor(hit,2); // GA_ROOT
            if(root==hwnd||hit==hwnd)visible++;
        }
        return total>0&&visible==total;
    }

    static byte[] SamplePatch(Bitmap bmp){
        const int gw=24,gh=27;
        var buf=new byte[gw*gh*3];
        var data=bmp.LockBits(new Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            byte[] row=new byte[data.Stride];
            int k=0;
            for(int gy=0;gy<gh;gy++){
                int sy=Math.Min(bmp.Height-1,(int)((gy+0.5)*bmp.Height/gh));
                Marshal.Copy(IntPtr.Add(data.Scan0,sy*data.Stride),row,0,row.Length);
                for(int gx=0;gx<gw;gx++){
                    int sx=Math.Min(bmp.Width-1,(int)((gx+0.5)*bmp.Width/gw));
                    int off=sx*4;
                    buf[k++]=row[off];
                    buf[k++]=row[off+1];
                    buf[k++]=row[off+2];
                }
            }
        }finally{
            bmp.UnlockBits(data);
        }
        return buf;
    }

    static double PatchDiff(byte[] a,byte[] b){
        if(a==null||b==null||a.Length!=b.Length)return 255.0;
        long sum=0;
        for(int i=0;i<a.Length;i++)sum+=Math.Abs(a[i]-b[i]);
        return sum/(double)a.Length;
    }

    void AutoChessTick(){
        try{
            if(autoBusy&&(DateTime.UtcNow-autoBusyStart).TotalSeconds>15){Log.Warn("auto watchdog reset");autoBusy=false;}
            if(paused||modalBusy||autoBusy||lowConfidencePaused||profile==null||!profile.IsValid||profile.Game!=Chess)return;
            if(selection!=Chess&&selection!=Auto)return;
            if(uiContext==null)uiContext=SynchronizationContext.Current;
            if(uiContext==null)return;
            if(!ChessRecognizer.Instance.IsReady){
                WaitFor("ONNX 模型未就绪："+ChessRecognizer.Instance.LoadError);
                return;
            }

            IntPtr h=IntPtr.Zero;
            int cw,ch;
            Point origin=Point.Empty;
            if(profile.IsDesktopRegion){
                var sb=Screen.PrimaryScreen.Bounds;
                origin=sb.Location;cw=sb.Width;ch=sb.Height;
            }else{
                h=ResolveTargetWindow();
                if(h==IntPtr.Zero||!Native.IsWindow(h)||Native.IsIconic(h)){
                    HideHints();WaitFor("等待游戏窗口…");return;
                }
                Native.RectangleEdges r;
                if(!Native.GetClientRect(h,out r)||r.right<220||r.bottom<220){
                    HideHints();WaitFor("等待游戏窗口恢复");return;
                }
                Native.ClientToScreen(h,ref origin);
                cw=r.right;ch=r.bottom;
            }

            PointF tl,tr,bl,br;
            profile.GetScaledCorners(cw,ch,out tl,out tr,out bl,out br);
            if(!profile.IsDesktopRegion&&!IsBoardUnoccluded(h,origin,tl,tr,bl,br)){
                HideHints();
                lastFrameSample=null;
                WaitFor("棋盘被其他窗口遮挡或超出屏幕 · 请把游戏棋盘完整露出");
                return;
            }

            RectangleF roi=profile.GetBoundingBox(cw,ch,0.12f);
            int rx=Math.Max(0,(int)Math.Floor(roi.X));
            int ry=Math.Max(0,(int)Math.Floor(roi.Y));
            int rw=Math.Min(cw-rx,(int)Math.Ceiling(roi.Width));
            int rh=Math.Min(ch-ry,(int)Math.Ceiling(roi.Height));
            if(rw<80||rh<80)return;

            Bitmap patch=new Bitmap(rw,rh,PixelFormat.Format32bppRgb);
            byte[] sample;
            try{
                using(var g=Graphics.FromImage(patch))g.CopyFromScreen(origin.X+rx,origin.Y+ry,0,0,new Size(rw,rh));
                sample=SamplePatch(patch);
            }catch{
                patch.Dispose();
                HideHints();
                return;
            }

            double diffFromSettled=PatchDiff(sample,settledFrameSample);
            double diffFromPrev=PatchDiff(sample,lastFrameSample);
            lastFrameSample=sample;
            lastScreenOrigin=origin;
            lastTl=tl;lastTr=tr;lastBl=bl;lastBr=br;

            // Fast path: if pixels match last settled reliable board, zero ONNX overhead!
            if(hasSettledReliable && diffFromSettled<1.8 && tracker.LastBoard!=null){
                patch.Dispose();
                if(tracker.Turn==tracker.MySide){
                    string fen=Xiangqi.ToFen(tracker.LastBoard,tracker.MySide);
                    Analysis cur;string err;
                    lock(analysisLock){cur=fen==analysisKey?analysis:null;err=analysisError;}
                    if(cur!=null)RenderQuadChessAnalysis(cur,tracker.LastBoard,tracker.MySide,origin,tl,tr,bl,br,lastRedAtTop);
                    else if(!string.IsNullOrEmpty(err))WaitFor("分析提示："+err);
                    else RequestAnalysis(tracker.LastBoard,tracker.MySide);
                }else if(tracker.Turn!=0){
                    WaitFor("等待对手走棋");
                }
                return;
            }

            // Pixels changed! Immediately clear stale hints while re-recognizing.
            if(diffFromSettled>=1.8){
                HideHints();
            }

            PointF localTl=new PointF(tl.X-rx,tl.Y-ry);
            PointF localTr=new PointF(tr.X-rx,tr.Y-ry);
            PointF localBl=new PointF(bl.X-rx,bl.Y-ry);
            PointF localBr=new PointF(br.X-rx,br.Y-ry);
            int gen=autoGen;
            bool pixelsSettled=diffFromPrev<2.2;
            autoBusy=true;autoBusyStart=DateTime.UtcNow;

            var worker=new Thread(delegate(){
                RecognitionResult res=null;
                try{
                    // Build warped preview only when low confidence might need user inspection.
                    res=ChessRecognizer.Instance.Recognize(patch,localTl,localTr,localBl,localBr,true);
                }catch(Exception ex){
                    res=new RecognitionResult{FailureReason=ex.Message};
                }finally{
                    patch.Dispose();
                }
                try{
                    uiContext.Post(delegate{
                        try{HandleAutoRecognition(gen,res,sample,pixelsSettled,origin,tl,tr,bl,br);}
                        finally{
                            if(res!=null)res.Dispose();
                            autoBusy=false;
                        }
                    },null);
                }catch{
                    if(res!=null)res.Dispose();
                    autoBusy=false;
                }
            });
            worker.IsBackground=true;worker.Name="onnx-auto";worker.Start();
        }catch{autoBusy=false;}
    }

    void HandleAutoRecognition(int gen,RecognitionResult res,byte[] sample,bool pixelsSettled,
        Point origin,PointF tl,PointF tr,PointF bl,PointF br){
        if(gen!=autoGen||paused||modalBusy||lowConfidencePaused||res==null)return;
        lastOnnxMinConf=res.MinConfidence;
        lastOnnxMeanConf=res.MeanConfidence;
        lastOnnxMs=res.ElapsedMs;

        // Single frames can be corrupted by a glow, selection ring or animation.
        // Feed every frame into the temporal voter and only act on consensus.
        // Nothing here opens a blocking dialog; the video loop simply keeps
        // capturing, so a bad frame can never freeze the assistant.
        bool fromFusion=false;
        if(!res.IsReliable){
            videoFusion.Add(res);
            int[,] mergedBoard;bool mergedRed;float mergedMin,mergedMean;
            if(!videoFusion.TryConsensus(out mergedBoard,out mergedRed,out mergedMin,out mergedMean)){
                hasSettledReliable=false;
                ClearAnalysis();
                lastOnnxNote="视频比对中";Log.Info("video low frame min="+res.MinConfidence.ToString("0.000")+" mean="+res.MeanConfidence.ToString("0.000")+" frames="+videoFusion.Count);
                WaitFor("视频识别中 · 已采集 "+videoFusion.Count+" 帧，继续比对");
                return;
            }
            string videoReason;
            if(!ChessRecognizer.ValidateCanonicalBoard(mergedBoard,out videoReason)){
                hasSettledReliable=false;
                ClearAnalysis();
                lastOnnxNote="视频比对中：棋盘未通过校验";
                WaitFor("视频识别中 · 继续比对");
                return;
            }
            var merged=new RecognitionResult();
            merged.CanonicalBoard=mergedBoard;
            merged.RedAtTop=mergedRed;
            merged.MinConfidence=mergedMin;
            merged.MeanConfidence=mergedMean;
            merged.IsStructurallyValid=true;
            merged.IsHighConfidence=true;
            merged.ElapsedMs=res.ElapsedMs;
            res=merged;
            lastOnnxMinConf=mergedMin;
            lastOnnxMeanConf=mergedMean;
            lastOnnxNote="视频融合 "+videoFusion.Count+" 帧";
            fromFusion=true;Log.Info("video consensus frames="+videoFusion.Count+" min="+mergedMin.ToString("0.000")+" mean="+mergedMean.ToString("0.000"));
            videoFusion.Reset();
        }else{
            videoFusion.Reset();
        }

        // High-confidence & structurally valid board! Check turn consistency too.
        int[,] prevBoard=tracker.LastBoard;
        tracker.Update(res.CanonicalBoard,res.RedAtTop,profile.SideMode,profile.InitialTurn);
        string turnErr;
        if(!ChessRecognizer.ValidateTurnConsistency(res.CanonicalBoard,tracker.Turn,out turnErr)){
            hasSettledReliable=false;
            ClearAnalysis();
            lastOnnxNote=turnErr;
            WaitFor("视频识别中 · 行棋方校验未通过，继续采集");
            return;
        }

        hasSettledReliable=true;
        settledFrameSample=sample;
        lastRedAtTop=res.RedAtTop;
        lastOnnxNote=fromFusion?"视频融合识别正常":"识别正常";Log.Info("board accepted side="+tracker.MySide+" turn="+tracker.Turn+" fused="+fromFusion);

        if(tracker.Turn!=tracker.MySide){
            ClearAnalysis();
            WaitFor("等待对手走棋（"+(tracker.MySide==1?"我执红":"我执黑")+"）");
            if(home!=null)home.RefreshState();
            return;
        }

        string fen=Xiangqi.ToFen(res.CanonicalBoard,tracker.MySide);
        Analysis cur;string err;
        lock(analysisLock){cur=fen==analysisKey?analysis:null;err=analysisError;}
        if(cur==null){
            RequestAnalysis(res.CanonicalBoard,tracker.MySide);
            WaitFor("正在分析局面…");
        }else{
            RenderQuadChessAnalysis(cur,res.CanonicalBoard,tracker.MySide,origin,tl,tr,bl,br,res.RedAtTop);
        }
        if(home!=null&&!XiangqiTracker.SameBoard(prevBoard,res.CanonicalBoard))home.RefreshState();
    }

    void OpenLowConfidenceCorrection(RecognitionResult res){
        if(modalBusy)return;
        modalBusy=true;
        lowConfidencePaused=true;
        HideHints();
        ClearAnalysis();
        try{
            tray.ShowBalloonTip(2400,"识别置信度过低","已暂停出提示，请核对或修正当前棋盘。",ToolTipIcon.Warning);
            using(var dlg=new BoardCorrectionForm(res,tracker.MySide,tracker.Turn)){
                dlg.ShowDialog();
                if(dlg.Action==BoardCorrectionForm.CorrectionAction.ApplyFix && dlg.CorrectedCanonical!=null){
                    tracker.ApplyManualCorrection(dlg.CorrectedCanonical,dlg.CorrectedRedAtTop,dlg.CorrectedMySide,dlg.CorrectedTurn);
                    lowConfidencePaused=false;
                                hasSettledReliable=false;
                    settledFrameSample=null;
                    lastRedAtTop=dlg.CorrectedRedAtTop;
                    lastOnnxNote="已手动修正";
                    if(tracker.Turn==tracker.MySide){
                        RequestAnalysis(dlg.CorrectedCanonical,tracker.MySide);
                    }else{
                        WaitFor("等待对手走棋");
                    }
                }else if(dlg.Action==BoardCorrectionForm.CorrectionAction.RetryCapture){
                    RetryRecognition();
                }else if(dlg.Action==BoardCorrectionForm.CorrectionAction.Recalibrate){
                    modalBusy=false;
                    lowConfidencePaused=false;
                    OpenVisualCalibration();
                    return;
                }else{
                    paused=true;
                    lowConfidencePaused=false;
                    if(pauseItem!=null)pauseItem.Text="继续提示";
                    WaitFor("已暂停提示（等待修正）");
                }
            }
        }finally{
            modalBusy=false;
            if(home!=null)home.RefreshState();
        }
    }

    internal HomeSnapshot Snapshot(){
        var s=new HomeSnapshot();
        s.Game=selection; s.Paused=paused; s.Calibrating=modalBusy;
        s.LowConfidenceStopped=lowConfidencePaused;
        s.OnnxReady=ChessRecognizer.Instance.IsReady;
        s.OnnxMinConf=lastOnnxMinConf;
        s.OnnxMeanConf=lastOnnxMeanConf;
        s.OnnxMs=lastOnnxMs;
        s.OnnxNote=lastOnnxNote;
        s.HasProfile=profile!=null&&profile.IsValid;
        if(tracker.LastBoard!=null){
            s.Side=tracker.MySide==1?"我执红":"我执黑";
            s.TurnText=tracker.Turn==1?"红方走":tracker.Turn==-1?"黑方走":"未知";
        }else{
            s.Side=forcedSide==1?"红方 / 先手":forcedSide==2?"黑方 / 后手":"自动（下方为我方）";
            s.TurnText="--";
        }
        s.ThinkMs=engineSettings.ThinkMs; s.MultiPv=engineSettings.MultiPv;
        s.EngineEnabled=engineSettings.Enabled; s.Gpu=gpuName;
        string text=tray.Text??"";
        const string prefix="棋盘助手 · ";
        if(text.StartsWith(prefix,StringComparison.Ordinal))text=text.Substring(prefix.Length);
        if(text.Length==0||text=="棋盘落点助手"||text=="黑棋落点助手")text=s.HasProfile?"等待棋盘画面":"请先完成可视化框选";
        s.Status=text;
        Analysis a; string err;
        lock(analysisLock){a=analysis;err=analysisError;}
        s.AnalysisError=err;
        if(a!=null){
            s.Engine=a.Engine; s.EngineKind=a.Kind; s.Depth=a.Depth;
            for(int i=0;i<a.Candidates.Count&&i<5;i++){
                var c=a.Candidates[i];
                s.Moves.Add(new HomeMove{Text=c.Text,Prob=c.Probability,Cp=c.Cp});
            }
        }else s.Engine=engineSettings.Enabled?(string.IsNullOrEmpty(engineSettings.Path)?"外部引擎（自动检测）":"外部引擎"):"内置搜索";
        return s;
    }

    internal void ShowHome(){
        if(home==null||home.IsDisposed)home=new HomeWindow(this);
        home.Show();
        if(home.WindowState==FormWindowState.Minimized)home.WindowState=FormWindowState.Normal;
        home.Activate(); home.BringToFront();
    }

    internal void TogglePause(){
        paused=!paused;
        if(!paused)lowConfidencePaused=false;
        if(pauseItem!=null)pauseItem.Text=paused?"开始提示（"+hotkeyText+"）":"暂停提示（"+hotkeyText+"）";
        Log.Info("toggle pause -> "+paused);
        tray.ShowBalloonTip(1600,"提示状态",paused?"已暂停，切回游戏后不会再显示提示。":"已恢复提示。",ToolTipIcon.Info);
        if(paused)HideHints();
        if(home!=null)home.RefreshState();
    }

    internal void SelectGame(string gameName){
        if(string.IsNullOrEmpty(gameName))return;
        selection=gameName; paused=false; pinned=IntPtr.Zero;
        if(pauseItem!=null)pauseItem.Text="暂停提示";
        Reset();
        if(gamesMenu!=null)foreach(ToolStripMenuItem it in gamesMenu.DropDownItems)it.Checked=it.Text==gameName;
        tray.ShowBalloonTip(1600,"棋种","已选择 "+gameName+"。",ToolTipIcon.Info);
        if(home!=null)home.RefreshState();
    }

    internal void BeginCalibration(){OpenVisualCalibration();}
    internal void ImportFen(){ImportChess();}
    internal void OpenEndgameEditor(){EditChess();}
    internal void ResetBoard(){RetryRecognition();}
    internal void StartPuzzleSide(int mine){
        StartPuzzle(mine,mine);
        if(tracker.LastBoard!=null){
            int s=mine==2?-1:1;
            string reason;
            if(ChessRecognizer.ValidateTurnConsistency(tracker.LastBoard,s,out reason)){
                tracker.ApplyManualCorrection(tracker.LastBoard,tracker.RedAtTop,s,s);
                RequestAnalysis(tracker.LastBoard,s);
            }else{
                tray.ShowBalloonTip(2400,"切换执子失败",reason,ToolTipIcon.Warning);
            }
        }
        if(home!=null)home.RefreshState();
    }

    internal void ReloadEngine(){
        engineSettings=EngineSettings.Load();uciFailed=false;
        if(uci!=null){try{uci.Dispose();}catch{}uci=null;}
        if(engineSettings.Enabled){uci=new UciEngine(engineSettings);uci.WarmupAsync();}
        ClearAnalysis();
        tray.ShowBalloonTip(2200,"AI 分析",engineSettings.Enabled?"外部引擎: "+engineSettings.Path:"未配置外部引擎，使用内置搜索",ToolTipIcon.Info);
        if(home!=null)home.RefreshState();
    }

    internal void OpenEngineFolder(){
        try{
            string dir=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine");
            System.IO.Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start("explorer.exe",dir);
        }catch(Exception ex){tray.ShowBalloonTip(2200,"AI 分析",ex.Message,ToolTipIcon.Warning);}
    }

    internal void ApplyEngine(int think,int multipv){
        if(think<100)think=100; if(think>20000)think=20000;
        if(multipv<1)multipv=1; if(multipv>8)multipv=8;
        engineSettings.ThinkMs=think; engineSettings.MultiPv=multipv;
        string note="设置已保存";
        try{
            var sb=new StringBuilder();
            if(engineSettings.Path.Length>0)sb.AppendLine("path="+engineSettings.Path);
            if(engineSettings.Args.Length>0)sb.AppendLine("args="+engineSettings.Args);
            sb.AppendLine("think="+think); sb.AppendLine("multipv="+multipv);
            System.IO.File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine.ini"),sb.ToString(),Encoding.UTF8);
        }catch(Exception){
            note="engine.ini 只读，设置仅在本次会话生效";
        }
        uciFailed=false;
        if(uci!=null){try{uci.Dispose();}catch{}uci=null;}
        if(engineSettings.Enabled){uci=new UciEngine(engineSettings);uci.WarmupAsync();}
        ClearAnalysis();
        tray.ShowBalloonTip(2400,"AI 引擎",note+"。思考 "+think+" ms，" + multipv + " 个候选。",ToolTipIcon.Info);
        if(home!=null)home.RefreshState();
    }

    void OpenLogFile(){
        try{
            Log.Init();
            if(File.Exists(Log.Path))Process.Start(new ProcessStartInfo("notepad.exe",QuoteArg(Log.Path)){UseShellExecute=true});
            else OpenLogFolder();
        }catch(Exception ex){tray.ShowBalloonTip(2500,"日志",ex.Message,ToolTipIcon.Warning);}
    }
    void OpenLogFolder(){
        try{
            Log.Init();
            Directory.CreateDirectory(Log.DirectoryPath);
            Process.Start(new ProcessStartInfo("explorer.exe",QuoteArg(Log.DirectoryPath)){UseShellExecute=true});
        }catch(Exception ex){tray.ShowBalloonTip(2500,"日志",ex.Message,ToolTipIcon.Warning);}
    }
    static string QuoteArg(string value){return "\""+value+"\"";}    internal void ForceRestart(){
        try{
            var psi=new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"--restart");
            psi.UseShellExecute=true;
            psi.WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory;
            System.Diagnostics.Process.Start(psi);
        }catch(Exception){}
        ExitThread();
    }

    internal void ExitAssistant(){ExitThread();}
    internal void NotifyHomeHidden(){tray.ShowBalloonTip(1600,"仍在后台运行","双击托盘图标可重新打开主页面。",ToolTipIcon.Info);}
    void WaitFor(string status){cards.Hide();HideHints();tray.Text="棋盘助手 · "+status;}

    // Handles non-Xiangqi board games (Gomoku, Reversi, Go, Landlord).
    void Tick(){
        try{
            if(paused){WaitFor("已暂停");return;}
            if(modalBusy||lowConfidencePaused)return;
            if(profile!=null&&profile.IsValid&&profile.Game==Chess&&(selection==Chess||selection==Auto)){
                // Handled by AutoChessTick with resident ONNX Runtime.
                return;
            }
            if(profile==null&&(selection==Auto||selection==Chess)){
                WaitFor("请先完成首次可视化框选配置");
                return;
            }
            var h=Native.GetForegroundWindow();var title=new StringBuilder(256);Native.GetWindowText(h,title,title.Capacity);
            foreach(Form own in Application.OpenForms)if(own.IsHandleCreated&&own.Handle==h){HideHints();return;}
            string name=title.ToString().ToLowerInvariant();
            string detected=Detect(name),active=selection==Auto?detected:selection;
            if(active==Cards && detected==Cards && pinned!=IntPtr.Zero && !Native.IsWindow(pinned))pinned=IntPtr.Zero;
            if(active=="" || active==Chess || (pinned!=IntPtr.Zero?h!=pinned:detected!=active)){
                clicked=DateTime.MinValue;WaitFor("等待游戏窗口");return;
            }
            if(game!=h || active!=kind){Reset();game=h;kind=active;reversi=kind==Othello;}
            Native.RectangleEdges r; Native.GetClientRect(h,out r);
            Point origin=Point.Empty;Native.ClientToScreen(h,ref origin);
            if(r.right<220||r.bottom<220){WaitFor("等待完整棋盘");return;}
            var size=new Size(r.right,r.bottom);
            using(var image=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb)){
                using(var g=Graphics.FromImage(image))g.CopyFromScreen(origin,Point.Empty,size);
                if(kind==Cards){marker.Hide();source.Hide();cards.Render(image,origin);tray.Text="经典斗地主 · 校正参数请右击";return;}
                double scale=CaptureScale(kind,size.Width);
                using(var small=new Bitmap(image,(int)(size.Width*scale),(int)(size.Height*scale))){
                    var pixels=new Pixels(small);
                    if(pinned==IntPtr.Zero && previousSize!=size){
                        if((DateTime.UtcNow-scanned).TotalMilliseconds<900)return;
                        scanned=DateTime.UtcNow;
                        if(!Locate(pixels)){WaitFor("等待识别棋盘");return;}
                        previousSize=size;
                    }
                    StoneHint(pixels,name,origin,scale);
                }
            }
        }catch(ExternalException){previousSize=Size.Empty;WaitFor("等待游戏画面");}
    }

    void StoneHint(Pixels pixels,string name,Point origin,double scale){
        var board=Vision.Read(pixels,x,y,cells);
        if(board==null){if(pinned==IntPtr.Zero)previousSize=Size.Empty;WaitFor("等待棋盘清晰");return;}
        int black=0,white=0;
        foreach(int cell in board){if(cell==1)black++;if(cell==2)white++;}
        Observe(board,origin,scale);
        if(!clickedSide && name=="五子棋达人" && cells==15){int badge=Badge(pixels);if(badge!=0)player=badge;}
        UsePuzzleTurn();
        if(kind==Go){
            if(!puzzle && black+white==0){turn=1;ko=null;}
            else if(!puzzle && black+white==1&&black==1)turn=2;
        }else if(!reversi){
            if(black+white==cells*cells||Play.Finished(board)){player=0;WaitFor("本局结束");return;}
            if(!puzzle)turn=black==white?1:black==white+1?2:0;
        }else{
            if(!puzzle && black+white==4 && black==2 && white==2)turn=1;
            Point blackMove=Reversi.Choose(board,1),whiteMove=Reversi.Choose(board,2);
            if(blackMove.X<0 && whiteMove.X<0){WaitFor("无合法落点");return;}
            if(blackMove.X<0)turn=2;
            if(whiteMove.X<0)turn=1;
        }
        int mine=forcedSide==0?player:forcedSide;
        if(mine==0){WaitFor("请手动走一手，或选择执子方");return;}
        string side=mine==1?"黑方":"白方";
        if(turn==0){WaitFor("行棋方未知 · 请在残局指挥中指定");return;}
        if(turn!=mine){WaitFor(side+" · 等待回合");return;}
        Point move;
        if(kind==Go){
            if(!GoRules.Same(goCache,board)||cachedSide!=mine){
                if(goEngine.Available&&showHome){
                    if(!goThinking||!GoRules.Same(goThinkingBoard,board)||goThinkingSide!=mine){
                        if(uiContext==null)uiContext=SynchronizationContext.Current;
                        if(uiContext!=null){
                            goThinking=true;goThinkingStart=DateTime.UtcNow;
                            goThinkingBoard=(int[,])board.Clone();
                            goThinkingSide=mine;
                            int gen=++goGen;
                            int size=cells;
                            int sideToMove=mine;
                            int[,] snapshot=goThinkingBoard;
                            var worker=new Thread(delegate(){
                                bool pass=false;string note="";
                                Point answer=new Point(-1,-1);
                                try{
                                    answer=goEngine.Choose(snapshot,sideToMove,size,out pass,out note);
                                    if(answer.X<0&&!pass){
                                        answer=GoRules.Choose(snapshot,sideToMove,null);
                                        note=note.Length>0?"围棋引擎失败，内置兜底":note;
                                    }
                                }catch(Exception ex){
                                    note="围棋引擎异常: "+ex.Message;
                                    try{answer=GoRules.Choose(snapshot,sideToMove,null);}catch{}
                                }
                                bool wasPass=pass;Point result=answer;
                                try{uiContext.Post(delegate(object _){
                                    if(gen!=goGen)return;
                                    goThinking=false;
                                    goThinkingNote=note;
                                    cachedGo=wasPass?new Point(-1,-1):result;
                                    goCache=snapshot;
                                    cachedSide=sideToMove;
                                },null);}catch{goThinking=false;}
                            });
                            worker.IsBackground=true;worker.Name="go-engine";worker.Start();
                            WaitFor("围棋引擎 "+goEngine.Name+" 思考中…");
                            return;
                        }
                    }else{
                        WaitFor("围棋引擎 "+goEngine.Name+" 思考中…");
                        return;
                    }
                }
                cachedGo=GoRules.Choose(board,mine,ko);goCache=board;cachedSide=mine;
            }
            if(goThinking&&(DateTime.UtcNow-goThinkingStart).TotalSeconds>25){
                goGen++;goThinking=false;
                goThinkingNote="围棋引擎超时，已用内置兜底";Log.Warn("go watchdog reset");
                cachedGo=GoRules.Choose(board,mine,ko);goCache=board;cachedSide=mine;
            }
            if(goThinking){WaitFor("围棋引擎 "+goEngine.Name+" 思考中…");return;}
            move=cachedGo;if(move.X<0){WaitFor(goThinkingNote.Length>0?goThinkingNote:"建议停一手");return;}
        }else move=reversi?Reversi.Choose(board,mine):Play.Choose(board,mine);
        Point center=new Point(origin.X+(int)Math.Round((x.start+move.X*x.step)/scale),
                               origin.Y+(int)Math.Round((y.start+move.Y*y.step)/scale));
        marker.Place(center,x.step/scale,kind==Go?new Point[0]:Bearings.FromMove(board,move,mine,reversi));
        tray.Text=String.Format("{0} · {1}×{1} · {2} · 第 {3} 列，第 {4} 行{5}",kind,cells,side,move.X+1,move.Y+1,kind==Go?" · "+(goEngine.Available?goEngine.Name:"内置"):"");
    }

    protected override void ExitThreadCore(){
        timer.Stop();timer.Dispose();
        autoTimer.Stop();autoTimer.Dispose();
        mouse.Stop();mouse.Dispose();
        tray.Visible=false;tray.Dispose();
        if(home!=null){try{home.CloseForExit();home.Dispose();}catch{}home=null;}
        marker.Dispose();source.Dispose();trajectory.Dispose();panel.Dispose();try{goEngine.Dispose();}catch{}try{if(hotkey!=null)hotkey.Dispose();}catch{}Log.Info("Assistant exit");
        for(int i=0;i<ranked.Length;i++)if(ranked[i]!=null)ranked[i].Dispose();
        if(uci!=null){try{uci.Dispose();}catch{}uci=null;}
        ChessRecognizer.Shutdown();
        cards.Dispose();base.ExitThreadCore();
    }

    [STAThread] static void Main(string[] args){
        if(args!=null&&Array.IndexOf(args,"--restart")>=0)Thread.Sleep(1500);
        bool first; using(var guard=new Mutex(true,"Local\\GomokuBlackHint_3319",out first)){
            if(!first)return;
            Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); Application.EnableVisualStyles();
            Log.Init();Log.Info("Main start");
            Application.Run(new Assistant(true));
        }
    }
}
