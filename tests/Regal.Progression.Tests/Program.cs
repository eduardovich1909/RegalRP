using NeptuneEvo.Character;
int checks = 0;
void Equal<T>(T actual,T expected)
{
    if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"Expected {expected}, got {actual}");
    checks++;
}
void Throws<T>(Action action) where T:Exception
{
    try{action();}catch(T){checks++;return;}
    throw new Exception($"Expected {typeof(T).Name}");
}
Equal(ProgressionRules.Threshold(0),4L);
Equal(ProgressionRules.Threshold(1),8L);
Equal(ProgressionRules.Threshold(5),24L);
Equal(ProgressionRules.Threshold(int.MaxValue),8589934592L);
Equal(ProgressionRules.Grant(0,0,3),(0,3));
Equal(ProgressionRules.Grant(0,0,4),(1,0));
Equal(ProgressionRules.Grant(1,7,1),(2,0));
Equal(ProgressionRules.Grant(3,2,30),(4,16));
Equal(ProgressionRules.Grant(0,0,100),(6,16));
Equal(ProgressionRules.Grant(5,100,0),(8,16)); // legacy overflow preserves earned level and XP
Equal(ProgressionRules.Grant(20,3,0),(20,3));
Equal(ProgressionRules.Grant(0,0,int.MaxValue),(32767,65535));
Equal(ProgressionRules.Grant(100,0,404),(101,0));
Equal(ProgressionRules.Grant(int.MaxValue,0,1),(int.MaxValue,1));
Throws<OverflowException>(()=>ProgressionRules.Grant(int.MaxValue,int.MaxValue,1));
Throws<ArgumentOutOfRangeException>(()=>ProgressionRules.Grant(1,0,-1));
Throws<ArgumentOutOfRangeException>(()=>ProgressionRules.Grant(-1,0,1));
Throws<ArgumentOutOfRangeException>(()=>ProgressionRules.Grant(1,-1,1));
Equal(ProgressionRules.AdjustExperience(2,3,-3),(2,0));
Equal(ProgressionRules.AdjustExperience(2,3,-4),(1,7));
Equal(ProgressionRules.AdjustExperience(2,3,int.MinValue),(0,0));
Equal(ProgressionRules.AdjustExperience(0,1,-1),(0,0));
Equal(ProgressionRules.AdjustLevel(5,20,1),(6,20));
Equal(ProgressionRules.AdjustLevel(5,100,1),(9,4)); // preserve legitimate remainder
Equal(ProgressionRules.AdjustLevel(5,20,-4),(1,7)); // explicit admin demotion clamps remainder
Equal(ProgressionRules.AdjustLevel(2,3,int.MinValue),(0,3));
Throws<OverflowException>(()=>ProgressionRules.AdjustLevel(int.MaxValue,0,1));
// Compare to elementary progression for a wide representative range.
for(int level=0;level<50;level++)
for(int xp=0;xp<200;xp+=7)
{
    int target=level, remainder=xp+1000;
    while(remainder>=4*(target+1)){remainder-=4*(target+1);target++;}
    Equal(ProgressionRules.Grant(level,xp,1000),(target,remainder));
}
Console.WriteLine($"{checks} progression checks passed.");
