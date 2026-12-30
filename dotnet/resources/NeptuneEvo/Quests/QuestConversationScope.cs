using System.Threading;

namespace NeptuneEvo.Quests
{
    // A selected dialogue belongs to one exact runtime identity, not merely a
    // character name or a reused handle/UUID.
    public sealed class QuestConversationScope
    {
        private readonly object account;
        private readonly object character;
        private readonly object session;

        public QuestConversationScope(object account, object character, object session)
        {
            this.account = account;
            this.character = character;
            this.session = session;
        }

        public bool IsCurrent(object currentAccount, object currentCharacter, object currentSession)
            => account != null && character != null && session != null &&
               ReferenceEquals(account, currentAccount) &&
               ReferenceEquals(character, currentCharacter) &&
               ReferenceEquals(session, currentSession);

        public static bool TryConsume<T>(ref T current, T expected) where T : class
            => expected != null &&
               ReferenceEquals(Interlocked.CompareExchange(ref current, null, expected), expected);
    }
}
