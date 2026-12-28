const http = require('node:http');
const fs = require('node:fs/promises');
const path = require('node:path');
const types = {'.html':'text/html; charset=utf-8','.js':'application/javascript','.css':'text/css','.json':'application/json','.png':'image/png','.jpg':'image/jpeg','.svg':'image/svg+xml','.woff':'font/woff','.woff2':'font/woff2','.ttf':'font/ttf','.mp3':'audio/mpeg','.ogg':'audio/ogg'};
(async () => {
    const root = await fs.realpath(path.join(__dirname, '../client_packages/interface'));
    const inside = p => { const r = path.relative(root,p); return r && !r.startsWith('..'+path.sep) && r !== '..' && !path.isAbsolute(r); };
    http.createServer(async (req,res) => {
        if (!['GET','HEAD'].includes(req.method)) {res.writeHead(405);res.end();return;}
        try {
            const url = new URL(req.url,'http://127.0.0.1');
            const relative = decodeURIComponent(url.pathname).replace(/^\/+/, '') || 'index.html';
            const file = await fs.realpath(path.resolve(root,relative));
            if (!inside(file) || !((await fs.stat(file)).isFile())) throw Error('not found');
            const body = await fs.readFile(file);
            res.writeHead(200,{'Content-Type':types[path.extname(file)]||'application/octet-stream','X-Content-Type-Options':'nosniff'});
            res.end(req.method==='HEAD'?undefined:body);
        } catch {res.writeHead(404);res.end('Not found');}
    }).listen(8888,'127.0.0.1',()=>console.log('REGAL CEF preview: http://127.0.0.1:8888'));
})().catch(err=>{console.error(err.message);process.exitCode=1;});
