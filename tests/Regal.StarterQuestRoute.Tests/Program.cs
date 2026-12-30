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
if (StarterQuestRoute.Resolve(7,true,true,null,true) != D.Mentor ||
    StarterQuestRoute.Resolve(7,true,false,new[]{false,false},true) != D.Mentor ||
    StarterQuestRoute.Resolve(7,false,false,new[]{false,false},true) != D.Unavailable)
    throw new Exception("Completed accepted task must route to mentor, without reviving an inactive row.");
Console.WriteLine($"{cases.Length+3} starter quest route checks passed.");

var rewardLines = new[]{2,7,8,9,10,11,20,21,23,24,25,26,28,29,30,31,33};
int actionChecks = 0;
void Check(StarterQuestAction action, int line, int status, bool complete, int shownLine, int shownStatus, bool shownComplete, bool expected)
{
    actionChecks++;
    if (StarterQuestActions.Allows(action,line,status,complete,shownLine,shownStatus,shownComplete) != expected)
        throw new Exception($"Starter action {action}/{line}/{status}/{complete} unexpectedly accepted or rejected.");
}
foreach(int line in rewardLines)
{
    Check(StarterQuestAction.Perform,line,1,true,line,1,true,true);
    Check(StarterQuestAction.Perform,line,1,false,line,1,false,false);
    Check(StarterQuestAction.Perform,line,0,false,line,0,false,false);
    Check(StarterQuestAction.Perform,line,1,true,line,1,false,false);
    Check(StarterQuestAction.Take,line,0,false,line,0,false,true);
    Check(StarterQuestAction.Take,line,0,true,line,0,true,true);
    Check(StarterQuestAction.Take,line,1,false,line,1,false,false);
    Check(StarterQuestAction.Take,line,1,true,line,1,true,false);
}
foreach(int line in new[]{3,34})
{
    Check(StarterQuestAction.Perform,line,0,false,line,0,false,true);
    Check(StarterQuestAction.Take,line,0,false,line,0,false,false);
}
Check(StarterQuestAction.Take,0,0,false,0,0,false,true);
Check(StarterQuestAction.Perform,0,0,false,0,0,false,false);
Check(StarterQuestAction.Perform,8,0,false,7,1,true,false);
Check(StarterQuestAction.Perform,-1,1,true,-1,1,true,false);
Check(StarterQuestAction.Perform,35,1,true,35,1,true,false);
Check(StarterQuestAction.Take,12,0,false,12,0,false,false);
Check((StarterQuestAction)99,7,1,true,7,1,true,false);
Console.WriteLine($"{actionChecks} starter dialogue authorization checks passed.");
