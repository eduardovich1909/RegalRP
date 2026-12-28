using System;

namespace NeptuneEvo.Character
{
    internal enum SurvivalFoodKind { None, Food, Soda, Beer }

    internal readonly struct SurvivalSnapshot
    {
        public readonly int Hunger, Thirst, Milliseconds;
        public readonly ulong Revision;
        public SurvivalSnapshot(int hunger,int thirst,int milliseconds,ulong revision)
        { Hunger=hunger; Thirst=thirst; Milliseconds=milliseconds; Revision=revision; }
        public bool Valid => Hunger>=0 && Hunger<=100 && Thirst>=0 && Thirst<=100 &&
            Milliseconds>=0 && Milliseconds<SurvivalRules.PhaseMilliseconds;
    }

    internal readonly struct SurvivalAdvance
    {
        public readonly SurvivalSnapshot State;
        public readonly int Damage;
        public SurvivalAdvance(SurvivalSnapshot state,int damage){State=state; Damage=damage;}
    }

    internal static class SurvivalRules
    {
        public const int MinuteMilliseconds=60000;
        public const int HungerIntervalMinutes=5;
        public const int ThirstIntervalMinutes=3;
        // LCM(5,3,1) keeps both drain intervals and every HP boundary durable.
        public const int PhaseMilliseconds=15*MinuteMilliseconds;
        public const int DamagePerMinute=5;
        public static int DrainRate(int rate) => rate>=1&&rate<=100?rate:2;
        public static int RestoreRate(int rate,int defaultValue) => rate>=0&&rate<=100?rate:defaultValue;

        // These are REGAL's verified existing item IDs (ItemsInfo.ItemId),
        // not a copied item catalogue or external game balance.
        public static SurvivalFoodKind Classify(int itemId)
        {
            switch(itemId)
            {
                case 3: case 5: case 6: case 7: case 8: return SurvivalFoodKind.Food;
                case 9: case 10: return SurvivalFoodKind.Soda;
                case 4: return SurvivalFoodKind.Beer;
                default: return SurvivalFoodKind.None;
            }
        }

        public static SurvivalAdvance Advance(SurvivalSnapshot current,int elapsed,int hungerDrain,int thirstDrain)
        {
            if(!current.Valid||elapsed<=0||elapsed>PassiveProgressRules.MaxBatchMilliseconds||
                hungerDrain<1||hungerDrain>100||thirstDrain<1||thirstDrain>100)throw new ArgumentOutOfRangeException();
            int total=current.Milliseconds+elapsed,hunger=current.Hunger,thirst=current.Thirst,damage=0;
            // Process all crossed minute boundaries chronologically before reducing phase.
            // A drain that hits zero at a boundary incurs one HP loss, never two.
            for(int minute=current.Milliseconds/MinuteMilliseconds+1;minute<=total/MinuteMilliseconds;minute++)
            {
                if(minute%HungerIntervalMinutes==0)hunger=Math.Max(0,hunger-hungerDrain);
                if(minute%ThirstIntervalMinutes==0)thirst=Math.Max(0,thirst-thirstDrain);
                if(hunger==0||thirst==0)damage+=DamagePerMinute;
            }
            return new SurvivalAdvance(new SurvivalSnapshot(hunger,thirst,total%PhaseMilliseconds,checked(current.Revision+1)),damage);
        }

        public static int DamagedHealth(int health,int damage)
        {
            if(health<0||health>100||damage<0)throw new ArgumentOutOfRangeException();
            return Math.Max(0,health-damage);
        }

        public static SurvivalSnapshot Consume(SurvivalSnapshot current,int itemId,int foodRestore,int drinkRestore,int beerRestore)
        {
            var kind=Classify(itemId);
            if(!current.Valid||kind==SurvivalFoodKind.None||foodRestore<0||foodRestore>100||
                drinkRestore<0||drinkRestore>100||beerRestore<0||beerRestore>100)throw new ArgumentOutOfRangeException();
            int hunger=Math.Min(100,current.Hunger+(kind==SurvivalFoodKind.Food?foodRestore:0));
            int thirst=Math.Min(100,current.Thirst+(kind==SurvivalFoodKind.Soda?drinkRestore:kind==SurvivalFoodKind.Beer?beerRestore:0));
            return new SurvivalSnapshot(hunger,thirst,current.Milliseconds,checked(current.Revision+1));
        }
    }
}
