using NeptuneEvo.Quests;
using D = NeptuneEvo.Quests.StarterQuestRoute.Destination;
var cases = new (int line, bool active, bool uncertain, bool[] licenses, D result)[] {
    (7,true,false,new[]{false,false},D.DrivingSchool),
    (7,true,false,new[]{true,false,true},D.DrivingSchool),
    (7,true,false,new[]{false,true},D.Mentor),
    (7,true,true,new[]{false,true},D.Unavailable),
    (7,true,false,null,D.Unavailable),
    (7,true,false,new[]{true},D.Unavailable),
    (7,false,false,new[]{false,true},D.Unavailable),
    (-1,true,false,null,D.Unavailable),
    (35,true,false,null,D.Unavailable),
    (0,true,false,null,D.Mentor),
    (8,true,false,new[]{false,false},D.Mentor),
    (34,true,false,null,D.Mentor)
};
foreach(var c in cases)
    if(StarterQuestRoute.Resolve(c.line,c.active,c.uncertain,c.licenses)!=c.result)
        throw new Exception($"Unexpected route for line {c.line}, expected {c.result}");
Console.WriteLine($"{cases.Length} starter quest route checks passed.");
