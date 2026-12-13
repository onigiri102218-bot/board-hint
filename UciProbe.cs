using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
class UciProbe{
 static void Check(bool ok,string m){if(!ok)throw new Exception(m);}
 static void Main(string[] args){
  if(args.Length>0&&args[0]=="--mock"){Mock();return;}
  try{Run();}catch(Exception ex){Console.WriteLine(ex.GetType().Name+" "+ex.Message);Environment.ExitCode=1;}
 }
 static void Run(){
  var opening=Xiangqi.Parse(Xiangqi.Initial);
  string fen=Xiangqi.ToFen(opening,1);
  Console.WriteLine(fen);
  Check(fen.EndsWith(" w - - 0 1"),"fen side");
  var reparsed=Xiangqi.Parse(fen.Split(' ')[0]);
  for(int x=0;x<9;x++)for(int y=0;y<10;y++)Check(reparsed[x,y]==opening[x,y],"fen round trip");
  Check(Xiangqi.ToFen(opening,-1).EndsWith(" b - - 0 1"),"black side");
  Point from,to;
  Check(UciEngine.UciMove("h2e2",out from,out to)&&from==new Point(7,7)&&to==new Point(4,7),"uci move mapping");
  Check(!UciEngine.UciMove("z9z9",out from,out to),"bad uci move rejected");
  string exe=Assembly.GetEntryAssembly().Location;
  var settings=new EngineSettings{Path=exe,Args="--mock",ThinkMs=300,MultiPv=3,Enabled=true};
  using(var engine=new UciEngine(settings)){
   var analysis=engine.Analyze(fen,300,3);
   Check(analysis!=null,"no engine analysis: "+engine.Error);
   Console.WriteLine("engine={0} depth={1} kind={2} moves={3} note={4}",analysis.Engine,analysis.Depth,analysis.Kind,analysis.Candidates.Count,engine.Error);
   Check(analysis.Engine=="MockUci","engine name");
   Check(analysis.Candidates.Count==3,"multipv count");
   Check(analysis.Depth==4,"depth");
   Check(analysis.Kind=="访问次数","visit probabilities: "+analysis.Kind);
   Check(analysis.Candidates[0].Move.from==new Point(7,7)&&analysis.Candidates[0].Move.to==new Point(4,7),"best move");
   double sum=0;foreach(var c in analysis.Candidates)sum+=c.Probability;
   Console.WriteLine("probabilities {0:F3} {1:F3} {2:F3}",analysis.Candidates[0].Probability,analysis.Candidates[1].Probability,analysis.Candidates[2].Probability);
   Check(Math.Abs(sum-1)<1e-9,"policy normalised");
   Check(Math.Abs(analysis.Candidates[0].Probability-120.0/280.0)<1e-6,"visit share");
  }
  Console.WriteLine("Passed: FEN round trip, UCI move mapping and a live UCI engine session with policy probabilities.");
 }
 static void Mock(){
  string line;
  while((line=Console.ReadLine())!=null){
   if(line=="uci"){Console.WriteLine("id name MockUci");Console.WriteLine("id author Board Hint");Console.WriteLine("uciok");}
   else if(line=="isready")Console.WriteLine("readyok");
   else if(line.StartsWith("go")){
    Console.WriteLine("info depth 4 multipv 1 score cp 42 pv h2e2 h9g7");
    Console.WriteLine("info depth 4 multipv 2 score cp 30 pv h0g2 h9g7");
    Console.WriteLine("info depth 4 multipv 3 score cp 12 pv b2e2 h9g7");
    Console.WriteLine("info string h2e2 (0.00%) N: 120 (P: 31.50%) (Q: 0.10)");
    Console.WriteLine("info string h0g2 (0.00%) N: 90 (P: 24.00%) (Q: 0.05)");
    Console.WriteLine("info string b2e2 (0.00%) N: 70 (P: 19.00%) (Q: 0.01)");
    Console.WriteLine("bestmove h2e2");
    Console.Out.Flush();
   }else if(line=="quit")return;
  }
 }
}
