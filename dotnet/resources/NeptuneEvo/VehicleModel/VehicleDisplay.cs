// Generated from shared/vehicle-identity.cjs by scripts/generate-vehicle-identity.cjs.
// Display only; never use as a vehicle identifier.
using System;
using System.Collections.Generic;

namespace NeptuneEvo.VehicleModel
{
    internal static class VehicleDisplay
    {
        private static readonly Dictionary<string,string> Names = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
            { "16challenger", "Dodge Challenger" },
            { "206gti", "Peugeot 206 GTi" },
            { "apriora", "LADA Priora" },
            { "audir8", "Audi R8" },
            { "audirs7", "Audi RS 7" },
            { "auditt", "Audi TT" },
            { "bentleyc", "Bentley Continental" },
            { "bmwe38", "BMW 7 Series E38" },
            { "bmwi8", "BMW i8" },
            { "bmwm3", "BMW M3" },
            { "bmwm5", "BMW M5 F90" },
            { "bmwm8", "BMW M8" },
            { "bmwx5", "BMW X5" },
            { "bmwx6", "BMW X6 M" },
            { "brz13", "Subaru BRZ" },
            { "bug300ss", "Bugatti Chiron Super Sport 300+" },
            { "bug300ss2", "Bugatti Chiron Super Sport 300+" },
            { "bugatti", "Bugatti Chiron" },
            { "c7", "Chevrolet Corvette C7" },
            { "c8", "Chevrolet Corvette C8" },
            { "camry", "Toyota Camry" },
            { "dawn", "Rolls-Royce Dawn" },
            { "db11", "Aston Martin DB11" },
            { "diablosv", "Lamborghini Diablo SV" },
            { "dodgecharger", "Dodge Charger" },
            { "dodgeviper", "Dodge Viper" },
            { "eldorado59", "Cadillac Eldorado" },
            { "escalade900", "Cadillac Escalade" },
            { "ferrari488", "Ferrari 488" },
            { "ffastback66", "Ford Mustang Fastback" },
            { "fmustang95", "Ford Mustang" },
            { "fordraptor", "Ford F-150 Raptor" },
            { "ftype", "Jaguar F-Type" },
            { "fxxkevo", "Ferrari FXX K Evo" },
            { "g636x6", "Mercedes-Benz G 63 AMG 6x6" },
            { "gemera", "Koenigsegg Gemera" },
            { "impala67", "Chevrolet Impala" },
            { "jeepsrt8", "Jeep Grand Cherokee SRT" },
            { "lambo580", "Lamborghini Huracán LP 580-2" },
            { "lexusgsf", "Lexus GS F" },
            { "lp700r", "Lamborghini Aventador Roadster" },
            { "lx570", "Lexus LX 570" },
            { "m3gtr", "BMW M3 GTR" },
            { "m750li", "BMW 750Li" },
            { "markii", "Toyota Mark II" },
            { "mazdarx7", "Mazda RX-7" },
            { "mb63gls", "Mercedes-AMG GLS 63" },
            { "mbamggt", "Mercedes-AMG GT" },
            { "mbc63s", "Mercedes-AMG C 63 S" },
            { "mbe420", "Mercedes-Benz E 420" },
            { "mbg63", "Mercedes-AMG G 63" },
            { "minic", "MINI Cooper" },
            { "mlevox", "Mitsubishi Lancer Evolution X" },
            { "monza", "Ferrari Monza" },
            { "ngtr", "Nissan GT-R" },
            { "p1", "McLaren P1" },
            { "panamera", "Porsche Panamera" },
            { "rrcullinan", "Rolls-Royce Cullinan" },
            { "rrsvr", "Range Rover Sport SVR" },
            { "sian", "Lamborghini Sián" },
            { "silvias15", "Nissan Silvia S15" },
            { "subaruwrx", "Subaru WRX" },
            { "supra", "Toyota Supra" },
            { "taycan", "Porsche Taycan" },
            { "teslas", "Tesla Model S" },
            { "urus", "Lamborghini Urus" },
            { "volvoxc90", "Volvo XC90" },
            { "w223", "Mercedes-Benz S-Class W223" },
            { "zagatosb", "Aston Martin Vanquish Zagato Shooting Brake" },
        };
        public static string Text(string model)
        {
            return model != null && Names.TryGetValue(model.Trim(), out var name) ? name + " · RL" : model;
        }
    }
}
