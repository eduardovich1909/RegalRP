using NeptuneEvo.Quests;
using System.Threading;

var account = new object();
var character = new object();
var session = new object();
var scope = new QuestConversationScope(account, character, session);
int count = 0;
void Check(bool result, string title)
{
    if (!result) throw new Exception(title);
    count++;
}
Check(scope.IsCurrent(account,character,session), "exact identity");
Check(!scope.IsCurrent(new object(),character,session), "replaced account");
Check(!scope.IsCurrent(account,new object(),session), "replaced character");
Check(!scope.IsCurrent(account,character,new object()), "replaced session");
Check(!scope.IsCurrent(account,character,null), "disconnected session");
Check(!new QuestConversationScope(null,character,session).IsCurrent(null,character,session), "no account");
Check(!new QuestConversationScope(account,null,session).IsCurrent(account,null,session), "no character");
Check(!new QuestConversationScope(account,character,null).IsCurrent(account,character,null), "no session");
object current = null;
var first = new object();
Check(!QuestConversationScope.TryConsume(ref current,first), "no dialogue");
Check(!QuestConversationScope.TryConsume(ref current,null), "no dialogue and no expectation");
current = first;
Check(QuestConversationScope.TryConsume(ref current,first) && current==null, "actual close consumes");
Check(!QuestConversationScope.TryConsume(ref current,first), "repeat close denied");
var next = new object();
current = next;
Check(!QuestConversationScope.TryConsume(ref current,first) && ReferenceEquals(current,next), "stale captured selection cannot clear newer selection");
Check(!QuestConversationScope.TryConsume(ref current,null) && ReferenceEquals(current,next), "null expected cannot clear selection");
int consumed = 0;
Parallel.For(0,1000,_=> {
    if (QuestConversationScope.TryConsume(ref current,next)) Interlocked.Increment(ref consumed);
});
Check(consumed==1 && current==null, "1000 concurrent closes only consume once");
current = new object();
var third = current;
Check(QuestConversationScope.TryConsume(ref current,third), "subsequent actual conversation works");
Console.WriteLine($"{count} quest conversation scope checks passed.");
