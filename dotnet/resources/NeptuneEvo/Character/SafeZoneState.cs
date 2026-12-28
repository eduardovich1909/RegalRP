using System;
using System.Collections.Generic;
using System.Linq;

namespace NeptuneEvo.Character
{
    // Per-session monotonic evidence. Samples must remain reasonably continuous.
    // Leaving every enabled zone, war, disabled protection, replacement or a gap
    // invalidates warm-up immediately. Physical membership is independent of combat policy.
    internal sealed class SafeZoneState
    {
        public const int WarmupMilliseconds=15000,MaximumSampleGap=2000;
        private object actor;
        private long since=-1,last=-1;
        private HashSet<int> physical=new HashSet<int>();
        public bool Present{get;private set;}
        public bool Protected{get;private set;}
        public bool Published{get;set;}
        public int PolicyVersion{get;set;}=-1;
        public bool Changed{get;private set;}
        public int[] Entered{get;private set;}=Array.Empty<int>();
        public void Observe(object exactActor,long now,IEnumerable<int> membership,ISet<int> disabled,bool war,bool protectionEligible)
        {
            if(!ReferenceEquals(actor,exactActor))
            {
                actor=exactActor;since=last=-1;physical.Clear();Present=Protected=false;Published=false;PolicyVersion=-1;
            }
            var next=exactActor==null?new HashSet<int>():new HashSet<int>(membership??Array.Empty<int>());
            Entered=next.Where(x=>!physical.Contains(x)).OrderBy(x=>x).ToArray();
            physical=next;
            bool present=exactActor!=null&&!war&&next.Any(x=>disabled==null||!disabled.Contains(x));
            bool eligible=present&&protectionEligible;
            if(!eligible||now<0){since=-1;last=-1;}
            else
            {
                if(since<0||last<0||now<last||now-last>MaximumSampleGap)since=now;
                last=now;
            }
            bool protection=eligible&&since>=0&&now-since>=WarmupMilliseconds;
            Changed=Present!=present||Protected!=protection;
            Present=present;Protected=protection;
        }
    }
}
