import {CandidateActions} from '../../../../../components/candidate/candidate-actions';
export default async function Page({params}:{params:Promise<{id:string}>}){const {id}=await params;return <CandidateActions id={id} mode="interviews"/>;}
