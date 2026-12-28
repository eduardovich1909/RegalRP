const fs = require('node:fs');
const path = require('node:path');
module.exports = class RegalHtmlPlugin {
    apply(compiler) {
        compiler.hooks.thisCompilation.tap('RegalHtmlPlugin', compilation => {
            compilation.hooks.processAssets.tap({
                name: 'RegalHtmlPlugin',
                stage: compiler.webpack.Compilation.PROCESS_ASSETS_STAGE_ADDITIONAL,
            }, () => {
                const filename = compiler.options.output.filename;
                if (typeof filename !== 'string' || !/^build(?:ru|en)?\/bundle\.js$/.test(filename)) {
                    throw new Error('Unsupported CEF output path');
                }
                const source = fs.readFileSync(path.join(__dirname, 'src/index.html'), 'utf8')
                    .replaceAll('__REGAL_BUILD_DIR__', path.posix.dirname(filename));
                compilation.emitAsset('index.html', new compiler.webpack.sources.RawSource(source));
                const root = path.resolve(compiler.options.output.path, 'cloud');
                const files = [];
                const walk = (dir) => {
                    if (!fs.existsSync(dir)) return;
                    for (const entry of fs.readdirSync(dir,{withFileTypes:true})) {
                        const file = path.join(dir,entry.name);
                        if(entry.isDirectory()) walk(file);
                        else if(entry.isFile() && /\.(?:png|jpe?g|svg|webp|gif|webm|mp4|ogg|mp3|wav|m4a|opus|flac)$/i.test(entry.name))
                            files.push(path.relative(root,file).split(path.sep).join('/'));
                    }
                };
                walk(root);
                compilation.emitAsset('cloud/manifest.js',new compiler.webpack.sources.RawSource('window.regalCloudFiles='+JSON.stringify(files.sort())+';\n'));
            });
        });
    }
};
