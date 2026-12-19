using System;
using BaiyeRecirculatingLavatory;
float watts=VisitRules.FilterWatts, rate=VisitRules.FilterKgPerSecond;
if (watts != 30f || rate != 1.25f || watts / rate != 24f)
    throw new Exception("filter rating or full-load J/kg");
CheckWaterLevel(0f, 0);
CheckWaterLevel(9.9f, 9);
CheckWaterLevel(9.999f, 9);
CheckWaterLevel(9.99995f, 10);
CheckWaterLevel(10f, 10);
CheckWaterLevel(24f, 24);
CheckWaterLevel(30f, 24);
CheckWaterLevel(-1f, 0);
Console.WriteLine("PASS water levels preserve the 10 kg threshold");
for (int kg = 0; kg <= 24; kg++)
{
    int lower = 0, upper = 0, shown = 0;
    for (int symbol = 0; symbol <= 24; symbol++)
    {
        if (!WaterLevelVisual.Visible(kg, symbol)) continue;
        shown++;
        if (symbol <= 10) lower = symbol;
        else upper = symbol - 10;
    }
    if (lower + upper != kg || lower != Math.Min(kg, 10) || shown != (kg > 10 ? 2 : 1))
        throw new Exception($"Double counted or missing water at {kg} kg");
}
Console.WriteLine("PASS all 25 float and overhead tank combinations");
for (int mask = 0; mask < 32; mask++)
{
    bool enabled=(mask&1)!=0, busy=(mask&2)!=0, reserved=(mask&4)!=0, water=(mask&8)!=0, room=(mask&16)!=0;
    var result=VisitRules.Evaluate(enabled,busy,reserved,water,room);
    if ((result==VisitBlock.Ready)!=(enabled && !busy && !reserved && water && room))
        throw new Exception("Availability mismatch: "+mask);
    if (enabled && busy && result!=VisitBlock.Busy) throw new Exception("Active wash hidden");
    if (enabled && !busy && reserved && result!=VisitBlock.Reserved) throw new Exception("Reservation hidden");
}
Console.WriteLine("PASS 32 visit availability combinations");

static void CheckWaterLevel(float mass, int expected)
{
    int actual = WaterLevelVisual.ForMass(mass);
    if (actual != expected)
        throw new Exception($"Water visual level for {mass} kg: expected {expected}, got {actual}");
}

foreach (float initial in new[] { 0f, 9.5f, 10f, 16.7f, 24f, 70f })
{
    float clean = initial, input = 0, output = 0;
    for (int tick = 0; tick < 3000; tick++)
    {
        float send = Math.Min(2f, VisitRules.Overflow(clean, 0f));
        clean -= send;
        output += send;
        float draw = VisitRules.MakeUp(clean, 10f, 2f);
        clean += draw;
        input += draw;
        if (tick >= 30 && (draw != 0 || send != 0)) throw new Exception("Idle flow");
    }
    if (clean != Math.Clamp(initial,10f,24f) || Math.Abs(initial + input - output - clean) > .0001f || input * output != 0)
        throw new Exception("Reserve balance");
}
Console.WriteLine("PASS 6 idle water scenarios x 3000 ticks; old excess drains once");
foreach (int direction in new[]{1,-1})
{
    double pelvis = direction * (.5 + .862 + InteractionVisual.SeatX);
    double hands = direction * (1.5 + .323 + InteractionVisual.WashX);
    if (Math.Abs(pelvis - direction * 154/256.0) > .025 ||
        Math.Abs(hands - direction * 349/256.0) > .025 ||
        Math.Abs(.858 + InteractionVisual.WashY - (768-349)/256.0) > .025 ||
        .546 + InteractionVisual.SeatY < (768-550)/256.0)
        throw new Exception("Interaction anchor mismatch");
}
var masks = new System.Collections.Generic.HashSet<int>();
for(int n=0;n<16;n++) masks.Add(InteractionVisual.Mask((n&1)>0,(n&2)>0,(n&4)>0,(n&8)>0));
if(masks.Count!=16) throw new Exception("Overlapping activities");
for(int n=0;n<=5;n++)
    if(InteractionVisual.Sand(n*4.8f)!=n) throw new Exception("Sand level "+n);
Console.WriteLine("PASS 2 mirrored anchor calculations, 16 masks, 6 filter levels");

if (VisitRules.Classify(false,null)!=Outlet.Missing ||
    VisitRules.Classify(true,null)!=Outlet.Rebuilding ||
    VisitRules.Classify(true,false)!=Outlet.NoSink ||
    VisitRules.Classify(true,true)!=Outlet.Routed)
    throw new Exception("Network classification");
foreach(Outlet route in Enum.GetValues<Outlet>())
foreach(float room in new[]{0f,.25f,1f})
foreach(float clean in new[]{0f,10f,23.5f,24f})
foreach(float paid in new[]{0f,.25f,1f})
{
    float sent=route==Outlet.Routed ? Math.Min(room,VisitRules.Overflow(clean,paid)) : 0;
    VisitRules.Split(clean-sent,paid,out float water,out float dirt);
    float excess=Math.Max(0f,clean+paid-24f);
    float expected=route==Outlet.Routed ? Math.Min(room,excess) : 0;
    if(Math.Abs(sent-expected)>.0001f || Math.Abs(dirt-(paid*.04f+excess-expected))>.0001f ||
       Math.Abs(clean-sent+water-Math.Min(24f,clean+paid))>.0001f)
        throw new Exception("Partial outlet split");
    if(clean==24 && paid==1){
        float free=16.2f;
        if(VisitRules.RoomForVisit(free,6.7f))throw new Exception("Overbooking");
        free+=paid;
        if(VisitRules.Evaluate(true,false,false,true,VisitRules.RoomForVisit(free,6.7f))!=VisitBlock.Ready)
            throw new Exception("Cycle 18");
        if(route==Outlet.Routed) Console.WriteLine($"QA room={room} sent={sent} dirt={dirt} waste space={free}");
    }
}
Console.WriteLine("PASS 144 combinations including unconnected, rebuilding, no sink, full and partial acceptance");
foreach(float capacity in new[]{0f,.25f,1f,-1f})
{
    float clean=10f;
    double solids=0,output=0;
    for(int visit=0;visit<100;visit++){
        clean-=10f;
        float dirty=16.7f;
        while(dirty>.0001f){
            float paid=Math.Min(VisitRules.FilterKgPerSecond*.2f,dirty);
            float room=capacity<0 ? visit%2 : capacity;
            float sent=Math.Min(room,VisitRules.Overflow(clean,paid));
            clean-=sent;
            output+=sent;
            VisitRules.Split(clean,paid,out float recovered,out float dirt);
            clean+=recovered;
            solids+=dirt;
            dirty-=paid;
            if(clean>24.0001f || clean<0)throw new Exception("Tank bounds");
        }
        if(visit<2 && output!=0)throw new Exception("Early drainage");
    }
    if(Math.Abs(clean-24f)>.001 || Math.Abs(solids+output-722.8)>.002 ||
       (capacity==0 && output!=0) || (capacity==1 && Math.Abs(output-656)>.002))
        throw new Exception("Long run");
    Console.WriteLine($"PASS 100 visits capacity={capacity} (-1 switching) water={output:F2} dirt={solids:F2}");
}
