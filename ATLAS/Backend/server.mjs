import http from 'node:http';
import {randomUUID,randomBytes,timingSafeEqual} from 'node:crypto';
const token=process.env.ATLAS_ADMIN_TOKEN;
if(!token || token.length<24) throw Error('Set ATLAS_ADMIN_TOKEN (24+ characters)');
const products=new Map(),orders=new Map();
const send=(res,status,value)=>{res.writeHead(status,{'Content-Type':'application/json','Cache-Control':'no-store'});res.end(JSON.stringify(value))};
async function body(req){let s='';for await(const chunk of req){s+=chunk;if(s.length>100000)throw Error('body too large')}return JSON.parse(s)}
function admin(req){const a=Buffer.from(req.headers.authorization||''),b=Buffer.from('Bearer '+token);return a.length===b.length&&timingSafeEqual(a,b)}
http.createServer(async(req,res)=>{
try{
const path=new URL(req.url,'http://localhost').pathname,m=req.method;
if(path.startsWith('/admin/')&&!admin(req))return send(res,401,{error:'unauthorized'});
if(m==='GET'&&path==='/products')return send(res,200,[...products.values()]);
if(m==='GET'&&path==='/admin/orders')return send(res,200,[...orders.values()]);
if(m==='POST'&&path==='/admin/products'){
 const p=await body(req);
 if(typeof p.name!=='string'||!p.name.trim()||p.name.length>200||!Number.isSafeInteger(p.price)||p.price<=0||p.price>10000000||!Number.isSafeInteger(p.stock)||p.stock<0||typeof p.image!=='string'||(p.image&&!p.image.startsWith('https://')))return send(res,400,{error:'invalid product'});
 const item={id:randomUUID(),name:p.name,price:p.price,stock:p.stock,image:p.image};products.set(item.id,item);return send(res,201,item);
}
if(m==='POST'&&path==='/orders'){
 const {ids}=await body(req);if(!Array.isArray(ids)||!ids.length||ids.length>100)return send(res,400,{error:'invalid cart'});
 const counts=new Map();for(const id of ids)counts.set(id,(counts.get(id)||0)+1);
 let total=0;for(const [id,n] of counts){const p=products.get(id);if(!p||p.stock<n)return send(res,409,{error:'stock'});total+=p.price*n}
 for(const [id,n] of counts)products.get(id).stock-=n;
 const o={id:randomUUID(),total,status:'created',code:randomBytes(18).toString('hex')};orders.set(o.id,o);return send(res,201,o);
}
const match=path.match(/^\/admin\/orders\/([^/]+)\/ready$/);
if(m==='POST'&&match){const o=orders.get(match[1]);if(!o||o.status!=='created')return send(res,409,{error:'invalid state'});o.status='ready';return send(res,200,o)}
return send(res,404,{error:'not found'});
}catch{return send(res,400,{error:'invalid request'})}
}).listen(8080,'127.0.0.1',()=>console.log('ATLAS demo API localhost:8080'));
