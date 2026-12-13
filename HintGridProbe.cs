using System;
using System.Drawing;
class Probe {
 static void Main(){
 foreach(int n in new[]{8,13,15,19}){
 bool rev=n==8; int lines=rev?9:n; int step=360/(lines-1);
 using(var b=new Bitmap(410,680))using(var g=Graphics.FromImage(b)){
 g.Clear(Color.Gray);g.FillRectangle(rev?Brushes.SeaGreen:Brushes.Wheat,18,198,(lines-1)*step+14,(lines-1)*step+14);
 for(int k=0;k<lines;k++){g.DrawLine(Pens.SaddleBrown,24+k*step,204,24+k*step,204+(lines-1)*step);g.DrawLine(Pens.SaddleBrown,24,204+k*step,24+(lines-1)*step,204+k*step);}
 var p=new Pixels(b);int selected=0;double best=0;
 foreach(int choice in rev?new[]{8}:new[]{15,19,13}){
 int l=rev?9:choice;var a=Vision.Locate(p,true,l);var d=Vision.Locate(p,false,l);
 double score=Math.Min(a.quality,d.quality)*Math.Sqrt(l);
 if(Math.Abs(a.step-d.step)<=1 && score>best){selected=choice;best=score;}
 }
 Console.WriteLine("Size {0}: detected {1}",n,selected);if(n!=selected)Environment.ExitCode=1;
 }}
 foreach(int side in new[]{1,2})foreach(int flip in new[]{1,-1}){
 var b=new int[15,15];int start=flip==1?2:12;
 for(int k=0;k<4;k++)b[start+flip*k,6]=side;
 b[start-flip,6]=3-side;var m=Play.Choose(b,side);
 if(m.X!=start+4*flip || m.Y!=6)throw new Exception("direction");
 }
 var r=new int[8,8];r[3,3]=r[4,4]=2;r[3,4]=r[4,3]=1;
 foreach(int s in new[]{1,2}){var m=Reversi.Choose(r,s);if(Reversi.Flips(r,m.X,m.Y,s)!=1)throw new Exception("flip");}
 }
}
