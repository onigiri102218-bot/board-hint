using System;
using System.Drawing;
using System.Diagnostics;
class EngineProbe{
 static void Check(bool ok,string m){if(!ok)throw new Exception(m);}
 static void Main(){
  var b=Xiangqi.Parse(Xiangqi.Initial);
  Check(ChessEngine.LegalMoves(b,1).Count==44,"red opening moves");
  Check(ChessEngine.LegalMoves(b,-1).Count==44,"black opening moves");
  var watch=Stopwatch.StartNew();
  long p1=ChessEngine.Perft(b,1,1),p2=ChessEngine.Perft(b,1,2),p3=ChessEngine.Perft(b,1,3);
  Console.WriteLine("perft {0} {1} {2} in {3}ms",p1,p2,p3,watch.ElapsedMilliseconds);
  foreach(var first in ChessEngine.LegalMoves(b,1)){
   int cap=ChessEngine.Make(b,first);
   var mine=ChessEngine.LegalMoves(b,-1);var theirs=Xiangqi.Legal(b,-1);
   if(mine.Count!=theirs.Count){
    Console.WriteLine("after {0},{1}->{2},{3}: fast={4} ref={5}",first.from.X,first.from.Y,first.to.X,first.to.Y,mine.Count,theirs.Count);
    foreach(var m in mine){bool has=false;foreach(var n in theirs)if(n.from==m.from&&n.to==m.to)has=true;if(!has)Console.WriteLine("  extra {0},{1}->{2},{3}",m.from.X,m.from.Y,m.to.X,m.to.Y);}
    foreach(var n in theirs){bool has=false;foreach(var m in mine)if(n.from==m.from&&n.to==m.to)has=true;if(!has)Console.WriteLine("  missing {0},{1}->{2},{3}",n.from.X,n.from.Y,n.to.X,n.to.Y);}
   }
   ChessEngine.Unmake(b,first,cap);
  }
  Check(p1==44&&p2==1920&&p3==79666,"opening perft");
  var a=ChessEngine.Analyze(b,1,400,5);
  Console.WriteLine("analysis depth={0} nodes={1} time={2}ms mate={3}",a.Depth,a.Nodes,a.ElapsedMs,a.Mate);
  double sum=0;
  foreach(var c in a.Candidates){
   c.Text=ChessEngine.Text(b,c.Move,1);
   sum+=c.Probability;
   Console.WriteLine("  {0} {1,5} cp  {2:P1}",c.Text,c.Cp,c.Probability);
  }
  Check(a.Candidates.Count==5,"five candidates");
  Check(Math.Abs(sum-1)<1e-9,"probabilities normalise");
  Check(a.Candidates[0].Probability>=a.Candidates[1].Probability,"ranked");
  var legal=ChessEngine.LegalMoves(b,1);bool found=false;
  foreach(var m in legal)if(m.from==a.Candidates[0].Move.from&&m.to==a.Candidates[0].Move.to)found=true;
  Check(found,"best move legal");
  // Mate in one for red: rook on e-file, black king boxed in.
  var mate=Xiangqi.Parse("3k5/9/8R/9/9/9/9/9/9/3K5");
  var ma=ChessEngine.Analyze(mate,1,300,3);
  Console.WriteLine("mate analysis: "+ma.Note+" depth="+ma.Depth+" best="+(ma.Candidates.Count>0?ma.Candidates[0].Cp:-999)+" mate="+ma.Mate);
  Check(ma.Mate,"mate spotted");
  Console.WriteLine("Passed: xiangqi perft, legal best move, normalised probabilities and mate detection.");
 }
}
