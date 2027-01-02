using Database;
using LinqToDB;
using LinqToDB.Data;
using NeptuneEvo.Database;

if(Environment.GetEnvironmentVariable("REGAL_TEST_DB_NAME")!="regal_test"||Environment.GetEnvironmentVariable("REGAL_DB_HOST")!="127.0.0.1")
    throw new InvalidOperationException("Disposable CI database only.");
DataConnection.DefaultSettings=new DatabaseSettings(new[]{new ConnectionInfo("MainDB","127.0.0.1",Environment.GetEnvironmentVariable("REGAL_DB_USER"),Environment.GetEnvironmentVariable("REGAL_DB_PASSWORD"),"regal_test")});
using var db=new ServerBD("MainDB");
string tag="rb_read_"+Guid.NewGuid().ToString("N")[..10],other=tag+"b";
int a=0,b=0,c=0;
void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
int Character(string suffix)
{
    db.Execute("INSERT INTO characters (firstname,lastname,money,lvl,exp,licenses,SelectedQuest,biz) VALUES (@name,'history',1000,0,0,'[]','','[]')",new DataParameter("name",tag+suffix));
    return db.Execute<int>("SELECT LAST_INSERT_ID()");
}
void Account(string login,int actor,int second)
{
    db.Execute(@"INSERT INTO accounts(login,email,password,hwid,ip,socialclub,redbucks,viplvl,vipdate,promocodes,bonuscodes,character1,character2,character3)
        VALUES(@l,@e,'dummy','','','',0,0,NOW(),'[]','[]',@a,@b,-2)",new DataParameter("l",login),new DataParameter("e",login+"@invalid.test"),new DataParameter("a",actor),new DataParameter("b",second));
}
void Change(string login,int before,int after,string reason,bool commit=true)
{
    using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
    var rows=db.Accounts.Where(x=>x.Login==login&&x.Redbucks==before);
    Check(rows.Set(x=>x.Redbucks,x=>x.Redbucks).Update()==1,"authoritative account row locked");
    Check(RbHistoryStore.Label(db,login,before,after,reason,()=>rows.Set(x=>x.Redbucks,after).Update())==1,"exact CAS");
    if(commit)tx.Commit();
}
RbHistoryPage Read(string login,int actor,int direction,string query="",string cursor="")=>RbHistoryStore.ReadOwned(db,login,actor,direction,query,cursor);
try
{
    Check(RbHistoryStore.Configure(db),"capture schema available");
    a=Character("a");b=Character("b");c=Character("c");Account(tag,a,b);Account(other,c,-1);
    Check(Read(tag,a,1).Rows.Length==0,"honest empty without opening-balance backfill");
    Change(tag,0,150,RbHistoryStore.Daily);Change(tag,150,100,RbHistoryStore.CasePurchase);
    Change(tag,100,100,RbHistoryStore.Generic);Change(tag,100,200,RbHistoryStore.CaseReward,false);
    Change(other,0,999,RbHistoryStore.Compensation);
    var own=Read(tag,a,1);Check(own.Balance==100&&own.Rows.Length==1&&own.Rows[0].Amount==150&&own.Rows[0].Reason==RbHistoryStore.Daily,"exact credit and durable transaction reason; rollback and replay absent");
    var spent=Read(tag,a,-1);Check(spent.Rows.Length==1&&spent.Rows[0].Amount==50&&spent.Rows[0].Reason==RbHistoryStore.CasePurchase,"positive displayed debit amount and exact reason");
    Check(Read(tag,b,1).Rows[0].Id==own.Rows[0].Id,"same account on second owned character");
    Check(Read(other,c,1).Rows.Single().Amount==999&&Read(tag,c,1)==null&&Read(other,a,-1)==null,"cross-account actor denied");
    Check(Read(tag,a,1,"ежедневная").Rows.Length==1&&Read(tag,a,1,"999").Rows.Length==0,"case-insensitive literal search scoped to owner and direction");
    Check(Read(tag,a,-1,"50").Rows.Length==1&&Read(tag,a,1,own.Rows[0].Date[..10]).Rows.Length==1,"amount/date search matches displayed values");
    Check(Read(tag,a,1,"%_").Rows.Length==0&&Read(tag,a,1,"' OR 1=1 --").Rows.Length==0,"query not interpreted as SQL or wildcards");
    Check(Read(tag,a,1,"",Read(other,c,1).Rows[0].Id)==null&&Read(tag,a,1,"",spent.Rows[0].Id)==null,"foreign or opposite-direction cursor rejected");
    for(int i=0;i<45;i++)db.Accounts.Where(x=>x.Login==tag).Set(x=>x.Redbucks,x=>x.Redbucks+1).Update();
    var page1=Read(tag,a,1);var page2=Read(tag,a,1,"",page1.Next);
    Check(page1.Rows.Length==40&&page1.Next==page1.Rows.Last().Id&&page2.Rows.Length==6&&page2.Next==null,"bounded keyset pagination");
    Check(page1.Rows.Concat(page2.Rows).Select(x=>x.Id).Distinct().Count()==46,"no duplicate across pages");
    Check(page1.Rows.First().Reason==RbHistoryStore.Generic&&page2.Rows.Last().Reason==RbHistoryStore.Daily,"generic exact change only; newest first");
    Check(db.Accounts.Single(x=>x.Login==tag).Redbucks==145&&db.Accounts.Single(x=>x.Login==other).Redbucks==999,"history queries never change actual balances");
    Check(Read(tag,a,0)==null&&Read(tag,a,1,new string('a',65))==null&&Read(tag,a,1,"","-1")==null,"strict input bounds");
}
finally
{
    db.Accounts.Where(x=>x.Login==tag||x.Login==other).Delete();
    db.Characters.Where(x=>x.Uuid==a||x.Uuid==b||x.Uuid==c).Delete();
}
