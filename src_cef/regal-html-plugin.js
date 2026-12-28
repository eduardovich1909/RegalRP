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
            });
        });
    }
};
