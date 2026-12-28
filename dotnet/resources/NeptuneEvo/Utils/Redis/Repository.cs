using System;
using GTANetworkAPI;
using NeptuneEvo.Utils.Redis.Models;
using Newtonsoft.Json;
using Redage.SDK;
using StackExchange.Redis;

namespace NeptuneEvo.Utils.Redis
{
    public class Repository
    {
        private static nLog Log = new nLog("Utils.Redis");

        private static ConnectionMultiplexer RedisInstance;

        private static string Global = $"{Main.ServerNumber}_global";
        
        public static bool Init()
        {
            
            try
            {
                var configurationOptions = new ConfigurationOptions
                {
                    EndPoints = { "127.0.0.1:6379" },
                    Password = Environment.GetEnvironmentVariable("REGAL_REDIS_PASSWORD") ?? throw new InvalidOperationException("Set REGAL_REDIS_PASSWORD.")
                };
                RedisInstance = ConnectionMultiplexer.Connect(configurationOptions);

                var sub = RedisInstance.GetSubscriber();

                sub.Subscribe(Global, GlobalHandler);
            
                Log.Write($"Start: All ok. For server: {Main.ServerNumber}", nLog.Type.Info);
                return true;
            }
            catch (Exception e)
            {
                Log.Write($"StartWork Exception: {e.GetType().Name}", nLog.Type.Error);
                return false;
            }
            
        }

        private static void GlobalHandler(RedisChannel channel, RedisValue message)
        {
            NAPI.Chat.SendChatMessageToAll(message);
        }
    }
}