using System;
using System.Drawing;
using System.Drawing.Drawing2D;
class ChessHintProbe{
 // A wooden xiangqi board with dark two-pixel rules, including the palace
 // diagonals, and pieces drawn as discs with red or black glyphs.
 const int Cell=40,Margin=50;
 static readonly Color Wood=Color.FromArgb(222,183,120),Rule=Color.FromArgb(110,80,45);
 public static Bitmap Frame(int[,] b){
  int w=Margin*2+Cell*8,h=Margin*2+Cell*9;
  var img=new Bitmap(w,h);
  using(var g=Graphics.FromImage(img)){
   g.Clear(Color.FromArgb(40,40,40));
   g.FillRectangle(new SolidBrush(Wood),Margin-18,Margin-18,Cell*8+36,Cell*9+36);
   using(var pen=new Pen(Rule,2)){
    for(int j=0;j<10;j++)g.DrawLine(pen,Margin,Margin+j*Cell,Margin+Cell*8,Margin+j*Cell);
    for(int i=0;i<9;i++){
     if(i==0||i==8)g.DrawLine(pen,Margin+i*Cell,Margin,Margin+i*Cell,Margin+Cell*9);
     else{g.DrawLine(pen,Margin+i*Cell,Margin,Margin+i*Cell,Margin+Cell*4);
          g.DrawLine(pen,Margin+i*Cell,Margin+Cell*5,Margin+i*Cell,Margin+Cell*9);}
    }
    g.DrawLine(pen,Margin+3*Cell,Margin,Margin+5*Cell,Margin+2*Cell);
    g.DrawLine(pen,Margin+5*Cell,Margin,Margin+3*Cell,Margin+2*Cell);
    g.DrawLine(pen,Margin+3*Cell,Margin+7*Cell,Margin+5*Cell,Margin+9*Cell);
    g.DrawLine(pen,Margin+5*Cell,Margin+7*Cell,Margin+3*Cell,Margin+9*Cell);
   }
   using(var font=new Font("SimSun",Cell*.5f,FontStyle.Bold))
   using(var red=new SolidBrush(Color.FromArgb(190,25,25)))
   using(var black=new SolidBrush(Color.FromArgb(15,15,15)))
   using(var face=new SolidBrush(Color.FromArgb(236,214,170)))
   using(var rim=new Pen(Color.FromArgb(120,90,50),2)){
    for(int x=0;x<9;x++)for(int y=0;y<10;y++)if(b[x,y]!=0){
     float cx=Margin+x*Cell,cy=Margin+y*Cell;
     g.FillEllipse(face,cx-Cell*.42f,cy-Cell*.42f,Cell*.84f,Cell*.84f);
     g.DrawEllipse(rim,cx-Cell*.42f,cy-Cell*.42f,Cell*.84f,Cell*.84f);
     string label="?";
     switch(Math.Abs(b[x,y])){
      case 1:label="帅将";break;case 2:label="仕士";break;case 3:label="相象";break;
      case 4:label="马";break;case 5:label="车";break;case 6:label="炮";break;case 7:label="兵卒";break;}
     string text=b[x,y]>0?label.Substring(0,1):label.Substring(label.Length-1);
     var size=g.MeasureString(text,font);
     g.DrawString(text,font,b[x,y]>0?red:black,cx-size.Width/2,cy-size.Height/2);
    }
   }
  }
  return img;
 }
 // The empty palace centres carry no piece, but the two diagonals cross there.
 // Counting their antialiased edges as black ink used to break every reading.
 static int[,] Read(int[,] b,out string note){
  using(var img=Frame(b)){
   var p=new Pixels(img);
   var ax=Vision.Locate(p,true,9);var ay=Vision.Locate(p,false,10);
   note=string.Format("grid x={0}/{1:F2} y={2}/{3:F2}",ax.start,ax.step,ay.start,ay.step);
   return Assistant.ReadChessColours(p,ax,ay);
  }
 }
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 static void Main(){
  var opening=Xiangqi.Parse(Xiangqi.Initial);
  string note;var read=Read(opening,out note);
  Console.WriteLine(note);
  Check(read!=null,"no colour grid");
  Check(read[4,1]==0&&read[4,8]==0,"palace centres read as pieces");
  int wrong=0;
  for(int x=0;x<9;x++)for(int y=0;y<10;y++)if(read[x,y]!=Math.Sign(opening[x,y]))wrong++;
  Console.WriteLine("mismatched squares: "+wrong);
  Check(Xiangqi.Match(opening,read,false),"opening position not recognised");
  var advisors=(int[,])opening.Clone();advisors[4,1]=advisors[3,0];advisors[3,0]=0;
  advisors[4,8]=advisors[3,9];advisors[3,9]=0;
  read=Read(advisors,out note);
  Check(read!=null,"no colour grid with advisors");
  Console.WriteLine(note);
  Check(read[4,1]==-1&&read[4,8]==1,"advisors on the palace centres lost");
  Check(Xiangqi.Match(advisors,read,false),"advisors position not recognised");
  Console.WriteLine("Passed: palace diagonals no longer add black pieces; opening and advisors match.");
 }
}
