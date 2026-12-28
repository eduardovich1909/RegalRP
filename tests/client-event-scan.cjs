const fs=require('fs'),p=require('path'),acorn=require('../src_client/node_modules/acorn');
const root=p.resolve(__dirname,'../src_client'), visited=new Set(), calls=[], issues=[], dynamic=[];
function visit(n,fn){if(!n||typeof n!=='object')return;if(n.type)fn(n);for(const [k,v] of Object.entries(n)){if(k==='loc'||k==='start'||k==='end')continue;if(Array.isArray(v))v.forEach(x=>visit(x,fn));else if(v&&typeof v==='object')visit(v,fn);}}
function file(f){if(visited.has(f))return;visited.add(f);try{
 const ast=acorn.parse(fs.readFileSync(f,'utf8'),{ecmaVersion:'latest',sourceType:'module',locations:true});
 function dependency(s){if(!s||!s.startsWith('.'))return;for(const c of [p.resolve(p.dirname(f),s),p.resolve(p.dirname(f),s+'.js'),p.resolve(p.dirname(f),s,'index.js')])if(fs.existsSync(c)&&fs.statSync(c).isFile()){if(c.endsWith('.js'))file(c);return}}
 visit(ast,n=>{if(n.type==='ImportDeclaration')dependency(n.source.value);
 if(n.type==='CallExpression'){
 if(n.callee.type==='Identifier'&&n.callee.name==='require')dependency(n.arguments[0]?.value);
 const c=n.callee;
 if(c.type==='MemberExpression'&&c.property.name==='callRemote'&&c.object?.type==='MemberExpression'&&c.object?.property.name==='events'&&c.object?.object.name==='mp'){
 const a=n.arguments[0]; const row={file:p.relative(root,f),line:n.loc.start.line,args:n.arguments.length-1,spread:n.arguments.some(x=>x.type==='SpreadElement')};if(a?.type==='Literal'&&typeof a.value==='string')calls.push({...row,event:a.value});else dynamic.push(row);
 }}})}catch(e){issues.push([p.relative(root,f),e.message])}}
file(p.join(root,'index.js'));console.log(JSON.stringify({visited:[...visited].map(x=>p.relative(root,x)),issues,calls,dynamic},null,2));
