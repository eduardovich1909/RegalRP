using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace NeptuneEvo.Accounts.Email
{
    // One scoped proof per live session/purpose, with a bounded lifetime and attempt budget.
    // Code plaintext exists only in the call to transport, and is never retained in a proof.
    public sealed class MailChallenges<T>
    {
        private readonly IMailTransport transport;
        private readonly Func<DateTime> clock;
        private readonly object gate=new object();
        private readonly Dictionary<(object,string),Entry> pending=new Dictionary<(object,string),Entry>();
        private readonly byte[] key=new byte[32];
        private sealed class Entry
        {
            public byte[] Digest;
            public DateTime Expires;
            public T Payload;
            public int Failures;
            public bool Sent;
        }
        public MailChallenges(IMailTransport transport, Func<DateTime> clock)
        {
            this.transport=transport; this.clock=clock;
            using var rng=RandomNumberGenerator.Create(); rng.GetBytes(key);
        }
        public bool Configured=>transport.Configured;
        private byte[] Digest(string code)
        {
            using var hmac=new HMACSHA256(key);
            return hmac.ComputeHash(Encoding.ASCII.GetBytes(code));
        }
        public async Task<bool> Send(object owner,string purpose,string address,T payload)
        {
            if (owner==null || string.IsNullOrEmpty(purpose) || !Configured || !SmtpMailTransport.ValidAddress(address))
                return false;
            var id=(owner,purpose);
            var code=RandomNumberGenerator.GetInt32(100000000).ToString("D8",CultureInfo.InvariantCulture);
            var entry=new Entry { Digest=Digest(code),Expires=clock().AddMinutes(15),Payload=payload };
            lock(gate)
            {
                Sweep();
                if(pending.TryGetValue(id,out var previous) && !previous.Sent) return false;
                if(!pending.ContainsKey(id) && pending.Count>=10000) return false;
                pending[id]=entry;
            }
            bool sent;
            try { sent=await transport.SendCode(address,purpose,code); }
            catch { sent=false; }
            lock(gate)
            {
                if(!pending.TryGetValue(id,out var current) || !ReferenceEquals(entry,current)) return false;
                if(!sent || entry.Expires<=clock()) {pending.Remove(id);return false;}
                entry.Sent=true; return true;
            }
        }
        public bool TryConsume(object owner,string purpose,string code,out T payload)
        {
            payload=default;
            if(owner==null || string.IsNullOrEmpty(purpose)) return false;
            lock(gate)
            {
                var id=(owner,purpose);
                if(!pending.TryGetValue(id,out var entry)) return false;
                if(entry.Expires<=clock()) {pending.Remove(id);return false;}
                if(!entry.Sent) return false;
                if(code==null || code.Length!=8 || code.Any(c=>c<'0'||c>'9') ||
                    !CryptographicOperations.FixedTimeEquals(entry.Digest,Digest(code)))
                {
                    if(++entry.Failures>=5) pending.Remove(id);
                    return false;
                }
                pending.Remove(id); payload=entry.Payload; return true;
            }
        }
        private void Sweep()
        {
            foreach(var id in pending.Where(p=>p.Value.Expires<=clock()).Select(p=>p.Key).ToList()) pending.Remove(id);
        }
        public void Prune(){lock(gate) Sweep();}
        public void Remove(object owner){lock(gate) foreach(var id in pending.Keys.Where(k=>ReferenceEquals(k.Item1,owner)).ToList()) pending.Remove(id);}
        public void Clear(){lock(gate) pending.Clear();}
    }
}
