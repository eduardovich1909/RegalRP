using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Database;
using NeptuneEvo.Houses;
using Redage.SDK;

namespace NeptuneEvo.Database.Models
{
    public class Houses
    {
        /***
         * Дома
         * Гаражи
         * Фурнитура
         */
        private static readonly nLog Log = new nLog("Database.Houses");
                
        private static volatile bool IsFlushing;
        public static bool HasPending => IsFlushing || HouseManager.Houses.Any(h => h.IsSave || h.IsFurnitureSave) || GarageManager.Garages.Values.Any(g => g.IsSave);
        public static void Start()
        {
            var thread = new Thread(() => Worker().GetAwaiter().GetResult());
            thread.IsBackground = true;
            thread.Name = "HousesSave";
            thread.Start();
        }
        private static async Task Worker()
        {
            while (true)
            {
                IsFlushing = true;
                try
                {
                    var houses = HouseManager.Houses
                        .Where(h => h.IsSave)
                        .ToList();
                    
                    var garages = GarageManager.Garages
                        .Select(g => g.Value)
                        .Where(g => g.IsSave)
                        .ToList();
                    
                    var houseFurnitures = HouseManager.Houses
                        .Where(h => h.IsFurnitureSave)
                        .ToList();
                    
                    if (houses.Count > 0 || garages.Count > 0 || houseFurnitures.Count > 0)
                    {
                        await using var db = new ServerBD("MainDB");//В отдельном потоке 
                        
                        foreach (var house in houses)
                            await house.Save(db);   
                        
                        //
                        
                        foreach (var garage in garages)
                            await garage.Save(db);
                        
                        //

                        foreach (var house in houseFurnitures)
                        {
                            house.IsFurnitureSave = false;
                            
                            if (!await FurnitureManager.Save(db, house.ID)) house.IsFurnitureSave = true;
                        }

                    }
                }
                catch (Exception e)
                {
                    Log.Write($"LogsWorker Exception: {e.ToString()}");
                }
                finally { IsFlushing = false; }
                await Task.Delay(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
            }
        }
    }
}