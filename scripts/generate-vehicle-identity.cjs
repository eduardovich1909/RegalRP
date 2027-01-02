const fs=require('node:fs');
const path=require('node:path');
const {names}=require('../shared/vehicle-identity.cjs');
const out=path.join(__dirname,'../dotnet/resources/NeptuneEvo/VehicleModel/VehicleDisplay.cs');
const content=`// Generated from shared/vehicle-identity.cjs by scripts/generate-vehicle-identity.cjs.
// Display only; never use as a vehicle identifier.
using System;
using System.Collections.Generic;

namespace NeptuneEvo.VehicleModel
{
    internal static class VehicleDisplay
    {
        private static readonly Dictionary<string,string> Names = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
${Object.entries(names).sort(([a],[b])=>a.localeCompare(b,'en')).map(([key,name])=>`            { ${JSON.stringify(key)}, ${JSON.stringify(name)} },`).join('\n')}
        };
        public static string Text(string model)
        {
            return model != null && Names.TryGetValue(model.Trim(), out var name) ? name + " · RL" : model;
        }
    }
}
`;
if(process.argv.includes('--check')){if(fs.readFileSync(out,'utf8')!==content)throw Error('Generated display names out of sync');}
else fs.writeFileSync(out,content);
