using System;
using System.Drawing;
using System.Linq;
class RuleCheck{
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static void Main(){
 var b=Xiangqi.Parse(Xiangqi.Initial);
 Check(Xiangqi.Legal(b,1).Count==44 && Xiangqi.Legal(b,-1).Count==44,"opening");
 int[,] mirror=new int[9,10];
 for(int x=0;x<9;x++)for(int y=0;y<10;y++)mirror[8-x,9-y]=Math.Sign(b[x,y]);
 Check(Xiangqi.Match(b,mirror,true)&&!Xiangqi.Match(b,mirror,false),"orientation");
 var m=Xiangqi.Best(b,1,Xiangqi.Legal(b,1));var moved=Xiangqi.Apply(b,m);
 Check(moved[m.from.X,m.from.Y]==0&&moved[m.to.X,m.to.Y]>0,"source and target");
 var pin=Xiangqi.Parse("4k4/9/9/9/4R4/9/9/9/9/4K4");
 Check(!Xiangqi.Legal(pin,1).Any(p=>p.from.X==4&&p.from.Y==4&&p.to.X!=4),"facing generals");
 int[,] go=new int[9,9];go[4,4]=2;go[3,4]=go[5,4]=go[4,3]=1;
 Check(GoRules.Choose(go,1,null)==new Point(4,5),"capture");
 var banned=(int[,])go.Clone();banned[4,4]=0;banned[4,5]=1;
 Check(GoRules.Choose(go,1,banned)!=new Point(4,5),"repetition");
 int[,] suicide=new int[9,9];
 for(int x=0;x<9;x++)for(int y=0;y<9;y++)suicide[x,y]=2;
 suicide[4,4]=suicide[0,0]=0;
 Check(GoRules.Choose(suicide,1,null).X<0,"suicide");
 foreach(int n in new[]{9,13,19})Check(GoRules.Choose(new int[n,n],1,null).X>=0,"go size");
 Console.WriteLine("Passed: Go capture, suicide, repeated position, 3 sizes; xiangqi opening, orientation, move, facing generals.");
 }}
