using System;
using System.Collections.Generic;
using System.Linq;
using NeptuneEvo.BattlePass.Models;

namespace NeptuneEvo.BattlePass
{
    // Read-only, detached projection. Existing claims and economy are not invoked.
    internal sealed class F2Snapshot
    {
        public int Actor { get; private set; }
        public int Season { get; private set; }
        public int Level { get; private set; }
        public int Exp { get; private set; }
        public int MaxExp { get; private set; }
        public int MaxLevel { get; private set; }
        public int Time { get; private set; }
        public int BonusMinutes { get; private set; }
        public int BonusExp { get; private set; }
        public bool IsPremium { get; private set; }
        public Reward[] Free { get; private set; }
        public Reward[] Premium { get; private set; }
        public TaskRow[] Day { get; private set; }
        public TaskRow[] Week { get; private set; }
        public TaskRow[] Missions { get; private set; }

        internal sealed class Reward
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public int Type { get; set; }
            public int ItemId { get; set; }
            public int Count { get; set; }
            public string Data { get; set; }
            public bool Claimed { get; set; }
        }
        internal sealed class TaskRow
        {
            public int Id { get; set; }
            public string Text { get; set; }
            public string Name { get; set; }
            public int Count { get; set; }
            public int MaxCount { get; set; }
            public int Exp { get; set; }
            public int Money { get; set; }
            public bool Done { get; set; }
            public bool Claimed { get; set; }
            public bool Available { get; set; }
            public bool Selected { get; set; }
        }
        internal static F2Snapshot Build(int actor, SeasonId season, bool male, BattlePassData bp,
            MissionData mission, IEnumerable<BattlePassReward> free, IEnumerable<BattlePassReward> premium,
            IEnumerable<BattlePassTask> definitions, int maxExp, int maxLevel, int bonusMinutes,
            int bonusExp, int missionExp, Func<int, bool> missionAvailable)
        {
            if(actor<=0||season==SeasonId.Close||!Enum.IsDefined(typeof(SeasonId),season)||bp==null||mission==null||
                maxExp<=0||maxLevel<=0||bonusMinutes<=0||bonusExp<0||missionExp<0||bp.Lvl<0||bp.Exp<0||bp.Time<0)
                throw new ArgumentException("Invalid battle pass snapshot state");
            var definitionsById=definitions.ToDictionary(x=>x.Id);
            Reward[] Track(IEnumerable<BattlePassReward> rows, List<int> claimed)
            {
                var ids=new HashSet<int>();
                var result=new List<Reward>();
                var taken=new HashSet<int>(claimed);
                foreach(var row in rows.Where(x=>x.Gender==BattlePassRewardGender.None||
                    (male ? x.Gender==BattlePassRewardGender.Man : x.Gender==BattlePassRewardGender.Woman)).OrderBy(x=>x.Id))
                {
                    if(row.Id<0||!ids.Add(row.Id)||!Enum.IsDefined(typeof(BattlePassRewardType),row.Type)||row.Count<0)
                        throw new ArgumentException("Ambiguous or invalid battle pass reward");
                    result.Add(new Reward{Id=row.Id,Name=row.Name??String.Empty,Type=(int)row.Type,
                        ItemId=row.ItemId,Count=row.Count,Data=row.Data??String.Empty,Claimed=taken.Contains(row.Id)});
                }
                return result.ToArray();
            }
            TaskRow[] Timed(IEnumerable<BattlePassTasks> rows) => rows.Select(x=>{
                var def=definitionsById[x.Index];
                return new TaskRow{Id=def.Id,Text=def.Text??String.Empty,Name=def.MissionName??String.Empty,Count=x.Count,
                    MaxCount=def.Count,Exp=def.Exp,Done=x.IsDone,Available=true};
            }).ToArray();
            var missions=mission.Tasks.Select(x=>{
                var def=definitionsById[x.Index];
                return new TaskRow{Id=def.Id,Text=def.Text??String.Empty,Name=def.MissionName??String.Empty,
                    Count=x.Count,MaxCount=def.Count,Exp=missionExp,Money=def.MissionMoney,
                    Done=x.IsDone,Claimed=x.IsReward,Available=missionAvailable(def.Id),Selected=mission.Select==def.Id};
            }).ToArray();
            return new F2Snapshot{Actor=actor,Season=(int)season,Level=bp.Lvl,Exp=bp.Exp,MaxExp=maxExp,
                MaxLevel=maxLevel,Time=bp.Time,BonusMinutes=bonusMinutes,BonusExp=bonusExp,IsPremium=bp.IsPremium,
                Free=Track(free,bp.TookReward),Premium=Track(premium,bp.TookRewardPremium),
                Day=Timed(bp.TasksDay),Week=Timed(bp.TasksWeek),Missions=missions};
        }
    }
}
