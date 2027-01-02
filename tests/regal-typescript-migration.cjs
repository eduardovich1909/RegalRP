'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { createRequire } = require('node:module');
const root = path.resolve(__dirname, '..');
const read = file => fs.readFileSync(path.join(root, file), 'utf8');
const json = file => JSON.parse(read(file));
function checkPackage(pkg, configs) {
    const pkgJson = json(`${pkg}/package.json`);
    assert.equal(pkgJson.devDependencies.typescript, '5.9.3', `${pkg}: pinned TypeScript`);
    assert.equal(pkgJson.devDependencies['ts-loader'], '9.5.4', `${pkg}: pinned loader`);
    const ts = json(`${pkg}/tsconfig.json`).compilerOptions;
    assert.equal(ts.strict, true);
    assert.equal(ts.noEmit, true);
    assert.equal(ts.allowJs, true);
    assert.equal(ts.checkJs, false);
    assert.equal(pkgJson.scripts.typecheck, 'tsc --noEmit --project tsconfig.json');
    const requirePkg = createRequire(path.join(root, pkg, 'package.json'));
    for (const config of configs) {
        let webpackConfig = requirePkg(`./${config}`);
        if (typeof webpackConfig === 'function') webpackConfig = webpackConfig({}, { mode: 'production' });
        assert(webpackConfig.resolve.extensions.includes('.ts'));
        assert(webpackConfig.resolve.extensions.includes('.js') || webpackConfig.resolve.extensions.includes('...'));
        assert(webpackConfig.module.rules.some(rule => rule.test?.test('example.ts') && JSON.stringify(rule.use || rule.loader).includes('ts-loader')));
    }
    return requirePkg('typescript');
}
const nativeTs = checkPackage('src_client', ['webpack.config.js']);
const cefTs = checkPackage('src_cef', ['webpack.config.js', 'webpackru.config.js', 'webpacken.config.js']);
// Compile representative good and bad calls against the production interfaces,
// rather than relying solely on the runtime tests or a type config flag.
function assertTypeContract(ts, pkg, text, expectedErrors) {
    const base = path.join(root, pkg);
    const virtualPath = path.join(base, '__regal_type_contract_virtual.ts');
    const config = ts.readConfigFile(path.join(base, 'tsconfig.json'), ts.sys.readFile);
    const parsed = ts.parseJsonConfigFileContent(config.config, ts.sys, base);
    assert.equal(parsed.errors.length, 0);
    const host = ts.createCompilerHost(parsed.options);
    const getSourceFile = host.getSourceFile.bind(host);
    host.getSourceFile = (file, languageVersion, ...rest) => file === virtualPath
        ? ts.createSourceFile(file, text, languageVersion, true)
        : getSourceFile(file, languageVersion, ...rest);
    const program = ts.createProgram([virtualPath], parsed.options, host);
    const errors = ts.getPreEmitDiagnostics(program);
    assert.deepEqual(errors.map(error => error.code), expectedErrors, errors.map(error=>ts.flattenDiagnosticMessageText(error.messageText, '\n')).join('\n'));
}
assertTypeContract(nativeTs, 'src_client', `import type { NativeUtilities } from './utils/utils';
declare const u: NativeUtilities;
const ok: number = u.getDistance({x:1,y:2,z:3},{x:0,y:0,z:0});
u.getDistance({x:1,y:2},{x:0,y:0,z:0});`, [2345]);
assertTypeContract(cefTs, 'src_cef', `import { wait } from './src/api/wait';
const ok: Promise<void> = wait(42);
wait('42');`, [2345]);
assertTypeContract(nativeTs, 'src_client', `import type { NativeValidators } from './utils/validator';
declare const validators: NativeValidators;
const rejected: boolean = validators.isInvalidLogin(null);
const accepted: boolean = validators.checkName2('Pavel');
validators.checkName2(42);`, [2345]);
assertTypeContract(cefTs, 'src_cef', `import { registrationIssues } from './src/api/regal-registration';
const result = registrationIssues(null, 'x@y.test', 'abcdefghij', 'abcdefghij');
const valid: boolean = result.login;
const wrong: string = result.repeat;`, [2322]);
assertTypeContract(nativeTs, 'src_client', `import { store, resume, type RememberStorage } from './player/session-storage';
const storage: RememberStorage = {data:{},flush(){}};
const result: boolean = store(storage,null);
resume(storage,'login',(name,token)=>{const event: 'server.session.resume' = name;const value: string = token;});
store({data:{}},'value');
resume(storage,'login',(event: 'wrong',token: string)=>{});`, [2345,2345]);
assertTypeContract(cefTs, 'src_cef', `import { snapshot, degrees } from './src/api/weather-forecast';
import { getWeatherIdToName, weatherName, type WeatherKind } from './src/views/player/hudevo/phonenew/components/weather/data';
const condition: WeatherKind = getWeatherIdToName(null, 12);
const label: string = weatherName[condition];
const v = snapshot('invalid');
if (v) {const temp: number | null = v.current.temp; const known: number = v.slots[0].temp; const bad: number = v.current.temp;}
const unknownCondition: WeatherKind = 'stormy';
const badDegrees: number = degrees(null);`, [2322,2322,2322]);
assertTypeContract(nativeTs, 'src_client', `import { snapshot, type WeatherSnapshot } from '../shared/weather-forecast.cjs';
const typed: WeatherSnapshot | null = snapshot({});
if (typed) {const rev: number = typed.revision; const bad: string = typed.revision;}`, [2322]);
assert(!fs.existsSync(path.join(root, 'src_client/phone/weather.js')));
assert(!fs.existsSync(path.join(root, 'src_cef/src/api/weather-forecast.mjs')));
assert(!fs.existsSync(path.join(root, 'src_cef/src/views/player/hudevo/phonenew/components/weather/data.js')));
assert(!fs.existsSync(path.join(root, 'src_client/player/session-storage.js')));
assert(read('src_client/index.js').includes("require('./utils/validator.ts')"));
assert(!fs.existsSync(path.join(root, 'src_client/utils/validator.js')));
assert(!fs.existsSync(path.join(root, 'src_cef/src/api/regal-registration.mjs')));
assert(read('src_client/index.js').includes("require('./utils/utils.ts')"));
assert(!fs.existsSync(path.join(root, 'src_client/utils/utils.js')));
assert(read('src_cef/src/main.js').includes("window.wait = wait"));
function transpile(ts, file) {
    const result = ts.transpileModule(read(file), {fileName: file, compilerOptions: {target:ts.ScriptTarget.ES2019,module:ts.ModuleKind.CommonJS,strict:true},reportDiagnostics:true});
    assert.equal(result.diagnostics.length, 0);
    return result.outputText;
}
const nativeGlobal = {};
class Vector3 {constructor(x,y,z){Object.assign(this,{x,y,z});}}
vm.runInNewContext(transpile(nativeTs, 'src_client/utils/utils.ts'), {global:nativeGlobal,mp:{Vector3},exports:{}});
const u = nativeGlobal.utils;
assert.equal(nativeGlobal.formatIntZero(3,2),'03');
assert.equal(nativeGlobal.formatIntZero('123',2),'23');
assert.equal(u.fixHash(-1),4294967295);
assert.equal(u.toInt32(2147483647),-2147483649); // Preserve historical boundary semantics.
assert.equal(u.toInt32(4294967295),-1);
assert.equal(u.toInt64(-2147483648),2147483648);
assert.equal(u.isFloatEqual(1,1.000009),true);
assert.equal(u.isFloatEqual(1,1.001),false);
assert.equal(u.isFloatEqual(1,1.01,0.02),true);
assert.equal(u.getDistance({x:0,y:0,z:0},{x:3,y:4,z:12}),13);
assert.equal(u.radiansToDegrees(Math.PI),180);
assert.equal(u.degreesToRadians(180),Math.PI);
const front = u.getFrontVector({x:10,y:20,z:30},0,5);
assert(front instanceof Vector3);
assert.deepEqual(front,new Vector3(10,25,30));
const cefExports = {};
const timers=[];
vm.runInNewContext(transpile(cefTs, 'src_cef/src/api/wait.ts'), {exports:cefExports,setTimeout:(fn,delay)=>timers.push({fn,delay})});
let resolved = false;
const p = cefExports.wait(123).then(()=>{resolved=true;});
assert.equal(timers.length,1);
assert.equal(timers[0].delay,123);
assert.equal(resolved,false);
timers[0].fn();
p.then(()=>{assert.equal(resolved,true); console.log('PASS mixed JS/TS webpack configurations and migrated native/CEF utility contracts');}).catch(error=>{console.error(error);process.exitCode=1;});
