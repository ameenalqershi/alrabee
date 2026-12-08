import {Jobs} from '../../components/public/jobs';
export default async function Page({searchParams}:{searchParams:Promise<Record<string,string|string[]|undefined>>}){
 const p=new URLSearchParams();for(const [k,v] of Object.entries(await searchParams)){if(Array.isArray(v))for(const item of v)p.append(k,item);else if(v!==undefined)p.append(k,v);}
 return <Jobs initialQuery={p.toString()}/>;
}
