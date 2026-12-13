using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
class WhiteHintProbe{
 const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static object Call(object o,string name,params object[] args){return o.GetType().GetMethod(name,flags).Invoke(o,args);}
 static void Set(object o,string name,object value){o.GetType().GetField(name,flags).SetValue(o,value);}
 static object Get(object o,string name){return o.GetType().GetField(name,flags).GetValue(o);}
 static void Check(bool v,string msg){if(!v)throw new Exception(msg);}
 static Pixels Frame(int[,] b){
 int n=b.GetLength(0);
 using(var img=new Bitmap(22+20*n,22+20*n))using(var g=Graphics.FromImage(img)){
 g.Clear(Color.Wheat);
 for(int i=0;i<n;i++){g.DrawLine(Pens.Tan,20+i*20,20,20+i*20,20*n);g.DrawLine(Pens.Tan,20,20+i*20,20*n,20+i*20);}
 for(int x=0;x<n;x++)for(int y=0;y<n;y++)if(b[x,y]!=0){
 int cx=20+20*x,cy=20+20*y;
 g.FillEllipse(b[x,y]==2?Brushes.Silver:Brushes.Black,cx-9,cy-9,18,18);
 if(b[x,y]==2){g.FillRectangle(Brushes.DarkGray,cx-5,cy-5,11,11);g.FillRectangle(Brushes.Red,cx+1,cy+1,5,5);}
 }return new Pixels(img);}
 }
 static void FrameCheck(Assistant a,int[,] b,bool show,string msg){
 Call(a,"StoneHint",Frame(b),"",new Point(0,0),1.0);
 bool v=((Marker)Get(a,"marker")).Visible;
 Check(v==show,msg+" "+((NotifyIcon)Get(a,"tray")).Text);
 }
 [STAThread]static void Main(){try{Run();}catch(Exception exc){while(exc!=null){Console.WriteLine(exc.GetType().Name+" "+exc.Message);Console.WriteLine(exc.StackTrace);exc=exc.InnerException;}Environment.ExitCode=1;}} static void Run(){
 using(var a=new Assistant()){
 Axis grid=new Axis{start=20,step=20};Set(a,"x",grid);Set(a,"y",grid);Set(a,"cells",15);
 Set(a,"kind","五子棋");Set(a,"forcedSide",2);
 var b=new int[15,15];for(int i=0;i<4;i++){b[3+i,5]=2;b[2*i,10]=1;}b[2,5]=1;
 FrameCheck(a,b,true,"ordinary white turn");
 var marker=(Marker)Get(a,"marker");Console.WriteLine(marker.Bounds+" "+((NotifyIcon)Get(a,"tray")).Text);Check(marker.Bounds.Contains(160,120),"white win");
 b[4,10]=0;b[6,10]=0;Call(a,"StartPuzzle",2,2);
 FrameCheck(a,b,true,"puzzle white despite counts");FrameCheck(a,b,true,"unchanged frame");
 b[8,8]=2;FrameCheck(a,b,false,"white moved");b[2,3]=1;FrameCheck(a,b,true,"black replied");
 var threat=new int[15,15];for(int i=0;i<4;i++)threat[4+i,4]=1;threat[3,4]=2;
 Check(Play.Choose(threat,2)==new Point(8,4),"white blocks black");
 Set(a,"cells",8);Set(a,"kind","黑白棋");Set(a,"reversi",true);
 var r=new int[8,8];r[3,3]=r[4,4]=2;r[3,4]=r[4,3]=1;Call(a,"StartPuzzle",2,2);FrameCheck(a,r,true,"white reversi");
 Set(a,"cells",9);Set(a,"kind","围棋");Set(a,"reversi",false);var g=new int[9,9];g[2,2]=g[4,4]=1;g[6,6]=2;
 Call(a,"StartPuzzle",2,2);FrameCheck(a,g,true,"white go midgame");
 Call(a,"ExitThreadCore");}
 Console.WriteLine("PASS: shaded and highlighted white pieces, white turn, win, block, composed positions, turn transitions, Reversi and Go.");
 }}
