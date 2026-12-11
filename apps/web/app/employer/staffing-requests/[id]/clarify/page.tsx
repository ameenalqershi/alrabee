import {StaffingWorkflow} from '../../../../../components/employer/staffing-workflow';
export default async function Page({params}:{params:Promise<{id:string}>}){
 const {id}=await params;return <StaffingWorkflow mode="clarify" id={id}/>;
}
