using NeptuneEvo.Character;
int tests=0;
void Equal<T>(T actual,T expected){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"Expected {expected}, got {actual}");tests++;}
void Throws<T>(Action action) where T:Exception{try{action();}catch(T){tests++;return;}throw new Exception($"Expected {typeof(T).Name}");}
var initial=new SurvivalSnapshot(100,100,0,0);
var part=SurvivalRules.Advance(initial,179999,2,2);
Equal(part.State.Hunger,100);Equal(part.State.Thirst,100);Equal(part.State.Milliseconds,179999);Equal(part.Damage,0);
var third=SurvivalRules.Advance(part.State,1,2,2);
Equal(third.State.Hunger,100);Equal(third.State.Thirst,98);Equal(third.State.Milliseconds,180000);Equal(third.State.Revision,2UL);
Equal(third.Damage,0);
var fifth=SurvivalRules.Advance(third.State,120000,2,2);
Equal(fifth.State.Hunger,98);Equal(fifth.State.Thirst,98);Equal(fifth.State.Milliseconds,300000);
var fifteenth=SurvivalRules.Advance(fifth.State,600000,2,2);
Equal(fifteenth.State.Hunger,94);Equal(fifteenth.State.Thirst,90);Equal(fifteenth.State.Milliseconds,0);
var emptyOne=SurvivalRules.Advance(new SurvivalSnapshot(2,50,240000,0),60000,2,2);
Equal(emptyOne.State.Hunger,0);Equal(emptyOne.State.Thirst,50);Equal(emptyOne.Damage,5);
var emptyBoth=SurvivalRules.Advance(new SurvivalSnapshot(2,2,840000,0),120000,2,2);
Equal(emptyBoth.State.Hunger,0);Equal(emptyBoth.State.Thirst,0);Equal(emptyBoth.Damage,10);
Equal(SurvivalRules.Advance(new SurvivalSnapshot(50,2,120000,0),60000,2,2).Damage,5);
Equal(SurvivalRules.Advance(new SurvivalSnapshot(2,2,0,0),300000,2,2).Damage,15);
var recovered=SurvivalRules.Consume(new SurvivalSnapshot(0,0,179999,0),9,30,10,10);
Equal(SurvivalRules.Advance(recovered,1,2,2).Damage,5); // hunger still zero
var bothFed=SurvivalRules.Consume(recovered,6,30,10,10);
Equal(SurvivalRules.Advance(bothFed,1,2,2).Damage,0);
Equal(SurvivalRules.Advance(bothFed,1,2,2).State.Thirst,8); // phase survives food
Equal(SurvivalRules.DamagedHealth(99,5),94);
Equal(SurvivalRules.DamagedHealth(3,5),0);
Equal(SurvivalRules.DamagedHealth(100,300),0);
Throws<ArgumentOutOfRangeException>(()=>SurvivalRules.DamagedHealth(101,5));
Throws<ArgumentOutOfRangeException>(()=>SurvivalRules.Advance(new SurvivalSnapshot(-1,20,0,0),1,1,1));
Throws<ArgumentOutOfRangeException>(()=>SurvivalRules.Advance(new SurvivalSnapshot(10,20,900000,0),1,1,1));
Throws<OverflowException>(()=>SurvivalRules.Advance(new SurvivalSnapshot(10,20,0,ulong.MaxValue),1,1,1));
Equal(SurvivalRules.DrainRate(0),2);Equal(SurvivalRules.DrainRate(200),2);Equal(SurvivalRules.DrainRate(2),2);
Equal(SurvivalRules.RestoreRate(-1,30),30);Equal(SurvivalRules.RestoreRate(0,30),0);
foreach(int id in new[]{3,5,6,7,8})Equal(SurvivalRules.Classify(id),SurvivalFoodKind.Food);
foreach(int id in new[]{9,10})Equal(SurvivalRules.Classify(id),SurvivalFoodKind.Soda);
Equal(SurvivalRules.Classify(4),SurvivalFoodKind.Beer);Equal(SurvivalRules.Classify(0),SurvivalFoodKind.None);
var fed=SurvivalRules.Consume(new SurvivalSnapshot(90,20,123,5),6,30,10,10);
Equal(fed.Hunger,100);Equal(fed.Thirst,20);Equal(fed.Milliseconds,123);Equal(fed.Revision,6UL);
var drank=SurvivalRules.Consume(fed,9,30,10,10);
Equal(drank.Thirst,30);Equal(drank.Hunger,100);Equal(drank.Revision,7UL);
var beer=SurvivalRules.Consume(drank,4,30,10,0);
Equal(beer.Thirst,30);Equal(beer.Revision,8UL); // still a consumed item even if restoration is configured zero
Throws<ArgumentOutOfRangeException>(()=>SurvivalRules.Consume(fed,10000,30,10,10));
Equal(SurvivalRules.Consume(new SurvivalSnapshot(100,100,0,0),6,30,10,10).Revision,1UL); // full needs cannot replay consumption
// Reuse a separate bounded clock: immediate food flush cannot steal an in-flight batch.
var clock=new PassivePlaytimeClock();clock.Start(1000);clock.Observe(2500,true);
Equal(clock.TryTakeImmediate(out var beforeEat),true);Equal(beforeEat.Milliseconds,1500);
Equal(clock.TryTakeImmediate(out _),false);Equal(clock.Complete(beforeEat,PassiveWriteOutcome.Applied),true);
clock.Observe(32500,true);Equal(clock.TryQueue(),true);Equal(clock.TryTakeImmediate(out var beforeQueued),true);
Equal(clock.TryTakeQueued(out _),false);Equal(clock.Complete(beforeQueued,PassiveWriteOutcome.Applied),true);
Console.WriteLine($"{tests} survival rule checks passed.");
