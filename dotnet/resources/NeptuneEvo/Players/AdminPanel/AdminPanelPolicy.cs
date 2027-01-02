using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NeptuneEvo.Players.AdminPanel
{
    internal enum AdminTarget { Global, Player, Vehicle }

    internal sealed class AdminAction
    {
        internal string Id {get;}
        internal string Title {get;}
        internal AdminTarget Target {get;}
        internal bool Confirmation {get;}
        internal IReadOnlyList<string> Commands {get;}
        internal AdminAction(string id,string title,AdminTarget target,bool confirmation,params string[] commands)
        {Id=id;Title=title;Target=target;Confirmation=confirmation;Commands=Array.AsReadOnly(commands);}
    }

    internal sealed class AdminArguments
    {
        private readonly SortedDictionary<string,object> values;
        internal AdminArguments(SortedDictionary<string,object> input){values=input;}
        internal int Int(string key)=>(int)values[key];
        internal string Text(string key)=>(string)values[key];
        internal bool Bool(string key)=>(bool)values[key];
        internal string Canonical=>JsonSerializer.Serialize(values);
        private static string Label(string key)
        {
            switch(key)
            {
                case "minutes":return "Минуты";case "days":return "Дни";case "reason":return "Причина";
                case "hp":return "Здоровье";case "amount":return "Сумма";case "rank":return "Уровень";
                case "id":return "ID";case "model":return "Модель";case "primaryColor":return "Основной цвет";
                case "secondaryColor":return "Дополнительный цвет";case "hour":return "Часы";case "minute":return "Минуты";
                case "second":return "Секунды";case "enabled":return "Состояние";
                default:return key;
            }
        }
        internal string Display=>string.Join("; ",values.Select(p=>Label(p.Key)+": "+
            (p.Value is bool enabled?(enabled?"Включить":"Выключить"):Convert.ToString(p.Value,CultureInfo.InvariantCulture))));

    }

    internal static class AdminPanelPolicy
    {
        // UI action IDs are independent of chat commands. The allowlist
        // provides capability metadata and strict parameter schema; neither
        // client strings nor enum reflection can invoke unrelated commands.
        private static readonly AdminAction[] Catalog=
        {
            new AdminAction("player.spectate","Наблюдать",AdminTarget.Player,true,"sp"),
            new AdminAction("player.teleportTo","Телепорт к игроку",AdminTarget.Player,true,"tp"),
            new AdminAction("player.teleportHere","Телепортировать игрока к себе",AdminTarget.Player,true,"metp"),
            new AdminAction("player.stats","Статистика",AdminTarget.Player,false,"stats"),
            new AdminAction("player.property","Имущество",AdminTarget.Player,false,"check"),
            new AdminAction("player.freeze","Заморозить",AdminTarget.Player,true,"fz"),
            new AdminAction("player.unfreeze","Разморозить",AdminTarget.Player,true,"unfz"),
            new AdminAction("player.mute","Выдать мут",AdminTarget.Player,true,"mute"),
            new AdminAction("player.unmute","Снять мут",AdminTarget.Player,true,"unmute"),
            new AdminAction("player.kick","Кикнуть",AdminTarget.Player,true,"kick"),
            new AdminAction("player.jail","Поместить в деморган",AdminTarget.Player,true,"jail"),
            new AdminAction("player.unjail","Освободить из деморгана",AdminTarget.Player,true,"unjail"),
            new AdminAction("player.warn","Выдать предупреждение",AdminTarget.Player,true,"warn"),
            new AdminAction("player.unwarn","Снять предупреждение",AdminTarget.Player,true,"unwarn"),
            new AdminAction("player.ban","Заблокировать персонажа",AdminTarget.Player,true,"ban"),
            new AdminAction("player.health","Изменить здоровье",AdminTarget.Player,true,"sethp"),
            new AdminAction("player.revive","Реанимировать",AdminTarget.Player,true,"revive"),
            new AdminAction("player.checkMoney","Проверить баланс",AdminTarget.Player,false,"checkmoney"),
            new AdminAction("player.checkWanted","Проверить розыск",AdminTarget.Player,false,"checkwanted"),
            new AdminAction("player.checkDim","Проверить измерение",AdminTarget.Player,false,"checkdim"),
            new AdminAction("player.punishmentInfo","Проверить наказания",AdminTarget.Player,false,"ptime"),
            new AdminAction("vehicle.repair","Починить транспорт",AdminTarget.Vehicle,true,"fixcarid"),
            new AdminAction("vehicle.flip","Перевернуть транспорт",AdminTarget.Vehicle,true,"flip"),
            new AdminAction("vehicle.teleportTo","Телепорт к транспорту",AdminTarget.Vehicle,true,"tpcar"),
            new AdminAction("vehicle.teleportHere","Телепортировать транспорт к себе",AdminTarget.Vehicle,true,"metpcar"),
            new AdminAction("vehicle.respawn","Вернуть транспорт фракции на спавн",AdminTarget.Vehicle,true,"spvehid"),
            // Existing CMD_deleteVehByID also checks delveh internally.
            new AdminAction("vehicle.deleteAdmin","Удалить админский транспорт",AdminTarget.Vehicle,true,"delvehid","delveh"),
            new AdminAction("vehicle.createAdmin","Создать временный админский транспорт",AdminTarget.Global,true,"veh"),
            new AdminAction("world.weather","Изменить погоду",AdminTarget.Global,true,"sw"),
            new AdminAction("world.time","Установить время",AdminTarget.Global,true,"st"),
            new AdminAction("world.lights","Изменить освещение мира",AdminTarget.Global,true,"sl"),
            new AdminAction("faction.setLeader","Назначить лидера фракции",AdminTarget.Player,true,"setleader"),
            new AdminAction("faction.removeLeader","Снять лидерство",AdminTarget.Player,true,"delleader"),
            new AdminAction("faction.removeMember","Исключить из фракции",AdminTarget.Player,true,"delfrac"),
            new AdminAction("faction.removeJob","Уволить с работы",AdminTarget.Player,true,"deljob"),
            new AdminAction("economy.giveCash","Выдать наличные",AdminTarget.Player,true,"givemoney"),
            new AdminAction("economy.giveRB","Выдать RB",AdminTarget.Player,true,"givereds"),
            new AdminAction("economy.giveVIP","Выдать VIP",AdminTarget.Player,true,"givevip"),
            new AdminAction("admin.grant","Выдать права администратора 1 уровня",AdminTarget.Player,true,"setadmin"),
            new AdminAction("admin.revoke","Снять права администратора",AdminTarget.Player,true,"deladmin"),
            new AdminAction("admin.rank","Изменить уровень администратора",AdminTarget.Player,true,"arank"),
            new AdminAction("admin.stopSpectate","Завершить наблюдение",AdminTarget.Global,true,"sp"),
            new AdminAction("admin.selfHeal","Восстановить своё здоровье",AdminTarget.Global,true,"hp"),
            new AdminAction("admin.toggleGodmode","Переключить бессмертие",AdminTarget.Global,true,"agm")
        };
        private static readonly Dictionary<string,AdminAction> ById=Catalog.ToDictionary(a=>a.Id,StringComparer.Ordinal);
        internal static IEnumerable<AdminAction> ForTarget(AdminTarget kind)=>Catalog.Where(a=>a.Target==kind);
        internal static bool TryGet(string id,out AdminAction action)
        {
            action=null;return id!=null&&id.Length<=40&&ById.TryGetValue(id,out action);
        }
        internal static bool Allowed(AdminAction action,int rank,Func<string,bool> canUse)=>
            rank>0&&action!=null&&canUse!=null&&action.Commands.All(canUse);
        internal static bool Visible(int viewerRank,int targetRank,bool hidden)=>
            viewerRank>0&&!(hidden&&targetRank>=6&&targetRank>viewerRank);
        internal static bool CanTarget(int viewerRank,int targetRank,bool self)=>
            viewerRank>0&&targetRank>=0&&targetRank<viewerRank&&!self;
        internal static bool CanChangeRank(int viewerRank,int targetRank,int newRank)=>
            CanTarget(viewerRank,targetRank,false)&&targetRank>=1&&newRank>=1&&newRank<=9&&newRank<viewerRank;
        internal static bool RequestId(string value)=>value!=null&&value.Length>=1&&value.Length<=64&&
            value.All(c=>c>='0'&&c<='9'||c>='a'&&c<='z'||c>='A'&&c<='Z'||c=='-');
        internal static bool OpaqueToken(string value)=>value!=null&&value.Length==32&&
            value.All(c=>c>='0'&&c<='9'||c>='a'&&c<='f');
        private static bool SafeReason(string value)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=160&&
            !value.Any(c=>char.IsControl(c)||char.IsSurrogate(c)||"'\"\\{}~<>&`".Contains(c));
        private static bool SafeModel(string value)=>value!=null&&Regex.IsMatch(value,@"\A[A-Za-z0-9_]{1,32}\z",RegexOptions.CultureInvariant);

        internal static bool TryArguments(AdminAction action,string json,out AdminArguments result)
        {
            result=null;
            if(action==null||json==null||json.Length<2||json.Length>512)return false;
            try
            {
                using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=3,AllowTrailingCommas=false,CommentHandling=JsonCommentHandling.Disallow});
                if(doc.RootElement.ValueKind!=JsonValueKind.Object)return false;
                var fields=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
                foreach(var member in doc.RootElement.EnumerateObject())
                    if(fields.ContainsKey(member.Name)||fields.Count>=4)return false;
                    else fields.Add(member.Name,member.Value);
                var values=new SortedDictionary<string,object>(StringComparer.Ordinal);
                bool I(string name,int min,int max)
                {
                    if(!fields.TryGetValue(name,out var value)||value.ValueKind!=JsonValueKind.Number||
                        !Regex.IsMatch(value.GetRawText(),@"\A-?(0|[1-9][0-9]*)\z",RegexOptions.CultureInvariant)||
                        !value.TryGetInt32(out var integer)||integer<min||integer>max)return false;
                    values.Add(name,integer);return true;
                }
                bool S(string name,Func<string,bool> valid)
                {
                    if(!fields.TryGetValue(name,out var value)||value.ValueKind!=JsonValueKind.String)return false;
                    var str=value.GetString();if(!valid(str))return false;
                    values.Add(name,str.Trim());return true;
                }
                bool B(string name)
                {
                    if(!fields.TryGetValue(name,out var value)||(value.ValueKind!=JsonValueKind.True&&value.ValueKind!=JsonValueKind.False))return false;
                    values.Add(name,value.GetBoolean());return true;
                }
                bool ok;
                switch(action.Id)
                {
                    case "player.mute":case "player.jail":ok=I("minutes",5,10080)&&S("reason",SafeReason);break;
                    case "player.kick":case "player.warn":ok=S("reason",SafeReason);break;
                    case "player.ban":ok=I("days",1,3650)&&S("reason",SafeReason);break;
                    case "player.health":ok=I("hp",0,100);break;
                    case "vehicle.createAdmin":ok=S("model",SafeModel)&&I("primaryColor",0,159)&&I("secondaryColor",0,159);break;
                    case "world.weather":ok=I("id",-1,14);break;
                    case "world.time":
                        ok=I("hour",-1,23)&&I("minute",-1,59)&&I("second",-1,59);
                        if(ok)
                        {
                            var hour=(int)values["hour"];var minute=(int)values["minute"];var second=(int)values["second"];
                            ok=hour>=0&&minute>=0&&second>=0||hour==-1&&minute==-1&&second==-1;
                        }
                        break;
                    case "world.lights":ok=B("enabled");break;
                    case "faction.setLeader":ok=I("id",1,1000);break;
                    case "economy.giveCash":ok=I("amount",1,1000000);break;
                    case "economy.giveRB":ok=I("amount",1,100000);break;
                    case "economy.giveVIP":ok=I("rank",1,5)&&I("days",1,1095);break;
                    case "admin.rank":ok=I("rank",1,9);break;
                    default:ok=fields.Count==0;break;
                }
                if(!ok||values.Count!=fields.Count)return false;
                result=new AdminArguments(values);return true;
            }
            catch(JsonException){return false;}
            catch(ArgumentException){return false;}
        }
    }
}
