using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    // Captured events are not complete financial history. Writers call Append
    // inside the SAME transaction as their authoritative balance/receipt changes.
    // No own cash-bank conversion is an external inflow or outflow.
    internal static class FinanceLedgerStore
    {
        internal const string BattlePass="battlepass";
        internal const string BankTransfer="bank-transfer";
        internal const string Payout="payout";
        internal const string Payday="payday";
        internal const string Shop="shop";
        internal const string Ticket="ticket";
        internal const string StateBusiness="state-business";
        internal static bool AppendStateBusiness(ServerBD db,int buyer,string id,int amount)
        {
            if(db==null||buyer<=0||amount<0||string.IsNullOrWhiteSpace(id))return false;
            return amount==0||Append(db,buyer,StateBusiness,id,-amount);
        }
        internal const string StateHouse="state-house";
        internal static bool AppendStateHouse(ServerBD db,int buyer,string id,int amount)
        {
            if(db==null||buyer<=0||amount<0||string.IsNullOrWhiteSpace(id))return false;
            return amount==0||Append(db,buyer,StateHouse,id,-amount);
        }
        // Private house/parking disposition: gross proceeds and acquisition cost,
        // separately identifiable from wages, service income, and cash conversions.
        internal const string PrivateHouseSale="house-private-sale";
        internal static bool AppendPrivateHouseSale(ServerBD db,int buyer,int seller,string id,int amount)
        {
            if(db==null||buyer<=0||seller<=0||buyer==seller||amount<=0||string.IsNullOrWhiteSpace(id))return false;
            return Append(db,buyer,PrivateHouseSale,id,-amount)&&Append(db,seller,PrivateHouseSale,id,amount);
        }
        // A private vehicle sale is a gross asset disposition/acquisition, not wages.
        internal const string PrivateVehicleSale="vehicle-private-sale";
        internal static bool AppendPrivateVehicleSale(ServerBD db,int buyer,int seller,string id,int amount)
        {
            if(db==null||buyer<=0||seller<=0||buyer==seller||amount<=0||string.IsNullOrWhiteSpace(id))return false;
            return Append(db,buyer,PrivateVehicleSale,id,-amount)&&Append(db,seller,PrivateVehicleSale,id,amount);
        }
        internal const string VehicleShowroom="vehicle-showroom";
        internal const string VehicleDealer="vehicle-dealer";
        internal static bool AppendShowroom(ServerBD db,int buyer,int seller,string id,int amount,int route)
        {
            if(db==null||buyer<=0||seller<0||route<1||route>3)return false;
            if(route==3)return amount==0&&seller==0; // RB purchases are not dollar movements.
            if(amount<=0||route==2&&seller!=0)return false;
            if(buyer==seller)return true; // own wallet to own bank
            string source=route==1?VehicleDealer:VehicleShowroom;
            return Append(db,buyer,source,id,-amount)&&(seller==0||Append(db,seller,source,id,amount));
        }
        internal const string Medkit="medkit";
        internal static bool AppendMedkit(ServerBD db,int buyer,int medic,string id,int amount,int fee)
        {
            if(db==null||buyer<=0||medic<=0||buyer==medic||amount<=0||fee<=0||fee>amount)return false;
            return Append(db,buyer,Medkit,id,-amount)&&Append(db,medic,Medkit,id,fee);
        }
        internal const string EmsHeal="ems-heal";
        internal static bool AppendEmsHeal(ServerBD db,int patient,int medic,string id,int amount)
        {
            if(db==null||patient<=0||medic<=0||patient==medic||amount<=0)return false;
            return Append(db,patient,EmsHeal,id,-amount)&&Append(db,medic,EmsHeal,id,amount);
        }
        internal const string TreasuryShop="treasury-shop";
        internal static bool AppendTreasuryShop(ServerBD db,int seller,int receipt,int amount)
        {
            if(db==null||seller<0||receipt<=0||amount<=0)return false;
            string id=receipt.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return seller==0||Append(db,seller,TreasuryShop,id,amount);
        }
        internal const string MechanicRepair="mechanic-repair";
        internal const string MechanicFuel="mechanic-fuel";
        internal static bool AppendMechanic(ServerBD db,int buyer,int seller,string id,int amount,bool fuel)
        {
            if(db==null||buyer<=0||seller<=0||buyer==seller||amount<=0)return false;
            string source=fuel?MechanicFuel:MechanicRepair;
            return Append(db,buyer,source,id,-amount)&&Append(db,seller,source,id,amount);
        }
        internal static bool AppendTicket(ServerBD db,int payer,int officer,string id,int amount,int fee)
        {
            if(db==null||payer<=0||officer<=0||payer==officer||amount<=0||fee<0||fee>amount)return false;
            return Append(db,payer,Ticket,id,-amount)&&(fee==0||Append(db,officer,Ticket,id,fee));
        }
        internal static bool AppendShop(ServerBD db,int buyer,int seller,int receipt,int amount)
        {
            if(db==null||buyer<=0||seller<0||receipt<=0||amount<=0)return false;
            if(buyer==seller)return true; // cash to own personal bank is not external.
            string id=receipt.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Append(db,buyer,Shop,id,-amount)&&(seller==0||Append(db,seller,Shop,id,amount));
        }
        internal static bool AppendPayout(ServerBD db,PayoutRow row)=>
            row!=null&&Append(db,row.Uuid,PayoutStore.IsPayday(row)?Payday:Payout,row.Source,row.Amount);
        // 0 = initialization not run; 1 = schema verified for this boot;
        // 2 = explicitly disabled for this boot. A missing optional analytics
        // migration must not disable otherwise valid legacy gameplay.
        private static int captureState;
        internal static bool ConfigureCapture(ServerBD db)
        {
            bool ready=false;
            try
            {
                if(db!=null&&db.Execute<int>(@"SELECT COUNT(*) FROM information_schema.TABLES
                    WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events' AND ENGINE='InnoDB'")==1&&
                    db.Execute<int>(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                    WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events'")==6&&
                    db.Execute<int>(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                    WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events' AND IS_NULLABLE='NO' AND (
                      (COLUMN_NAME IN ('actor','delta') AND DATA_TYPE='int' AND COLUMN_TYPE NOT LIKE '%unsigned%') OR
                      (COLUMN_NAME='source' AND DATA_TYPE='varchar' AND CHARACTER_MAXIMUM_LENGTH=24 AND COLLATION_NAME='ascii_bin') OR
                      (COLUMN_NAME='operation_key' AND DATA_TYPE='char' AND CHARACTER_MAXIMUM_LENGTH=64 AND COLLATION_NAME='ascii_bin') OR
                      (COLUMN_NAME='operation_id' AND DATA_TYPE='varchar' AND CHARACTER_MAXIMUM_LENGTH=150 AND COLLATION_NAME='utf8mb4_bin') OR
                      (COLUMN_NAME='occurred_utc' AND DATA_TYPE='datetime' AND DATETIME_PRECISION=6)
                    )")==6&&
                    db.Execute<int>(@"SELECT COUNT(*) FROM information_schema.STATISTICS
                    WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events' AND INDEX_NAME='PRIMARY'")==3&&
                    db.Execute<int>(@"SELECT COUNT(*) FROM information_schema.STATISTICS
                    WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events' AND INDEX_NAME='PRIMARY'
                      AND NON_UNIQUE=0 AND SUB_PART IS NULL AND (
                      (SEQ_IN_INDEX=1 AND COLUMN_NAME='actor') OR (SEQ_IN_INDEX=2 AND COLUMN_NAME='source') OR
                      (SEQ_IN_INDEX=3 AND COLUMN_NAME='operation_key'))")==3&&
                    db.Execute<int>(@"SELECT COUNT(*) FROM information_schema.STATISTICS
                    WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events'
                      AND INDEX_NAME='idx_regal_finance_actor_time'")==2&&
                    db.Execute<int>(@"SELECT COUNT(*) FROM information_schema.STATISTICS
                    WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='regal_finance_events'
                      AND INDEX_NAME='idx_regal_finance_actor_time' AND NON_UNIQUE=1 AND SUB_PART IS NULL
                      AND INDEX_TYPE='BTREE' AND (
                      (SEQ_IN_INDEX=1 AND COLUMN_NAME='actor') OR (SEQ_IN_INDEX=2 AND COLUMN_NAME='occurred_utc'))")==2)ready=true;
            }
            catch(Exception){ready=false;}
            Volatile.Write(ref captureState,ready?1:2);
            return ready;
        }

        internal static bool Append(ServerBD db,int actor,string source,string id,int delta)
        {
            if(db==null||actor<=0||delta==0||(source!=BattlePass&&source!=BankTransfer&&source!=Payout&&source!=Shop&&source!=Ticket&&source!=Payday&&source!=MechanicRepair&&source!=MechanicFuel&&source!=TreasuryShop&&source!=EmsHeal&&source!=Medkit&&source!=VehicleShowroom&&source!=VehicleDealer&&source!=StateBusiness&&source!=StateHouse&&source!=PrivateHouseSale&&source!=PrivateVehicleSale)||
                string.IsNullOrWhiteSpace(id)||id.Length>150)return false;
            int state=Volatile.Read(ref captureState);
            if(state==2)return true; // Explicitly disabled at startup, no claim of history.
            if(state!=1)throw new InvalidOperationException("Finance capture has not been configured.");

            using var sha=SHA256.Create();
            string key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-","").ToLowerInvariant();
            // The unique PK also rejects concurrent attempts. Never use INSERT IGNORE:
            // a malformed event or unexpected storage failure must roll back settlement.
            return db.Execute(@"INSERT INTO regal_finance_events(actor,source,operation_key,operation_id,delta,occurred_utc)
                SELECT @a,@s,@k,@i,@d,UTC_TIMESTAMP(6)
                WHERE NOT EXISTS (SELECT 1 FROM regal_finance_events WHERE actor=@a AND source=@s AND operation_key=@k)",
                new DataParameter("a",actor),new DataParameter("s",source),new DataParameter("k",key),
                new DataParameter("i",id),new DataParameter("d",delta))==1;
        }

        // Internal diagnostic/projection of CAPTURED events only. Not a complete
        // total and intentionally not connected to F2 until coverage is proven.
        private sealed class CapturedTotals
        {
            public long Earned {get;set;}
            public long Spent {get;set;}
        }
        internal static (long earned,long spent) ReadCaptured(ServerBD db,int actor,DateTime fromUtc,DateTime toUtc)
        {
            if(db==null||actor<=0||fromUtc.Kind!=DateTimeKind.Utc||toUtc.Kind!=DateTimeKind.Utc||fromUtc>=toUtc)
                throw new ArgumentException("Invalid finance scope");
            if(Volatile.Read(ref captureState)!=1)throw new InvalidOperationException("Finance capture unavailable.");

            var totals=db.Query<CapturedTotals>(@"SELECT
                COALESCE(SUM(CASE WHEN delta>0 THEN CAST(delta AS SIGNED) ELSE 0 END),0) AS Earned,
                COALESCE(SUM(CASE WHEN delta<0 THEN -CAST(delta AS SIGNED) ELSE 0 END),0) AS Spent
                FROM regal_finance_events WHERE actor=@a AND occurred_utc>=@f AND occurred_utc<@t",
                new DataParameter("a",actor),new DataParameter("f",fromUtc),new DataParameter("t",toUtc)).Single();
            return (totals.Earned,totals.Spent);
        }
    }
}
