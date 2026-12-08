import {Application} from '../../../../components/public/application';
export default async function Page({params}:{params:Promise<{id:string}>}){const {id}=await params;return <Application key={id} id={id}/>;}
