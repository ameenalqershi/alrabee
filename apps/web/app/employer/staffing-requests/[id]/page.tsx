import {StaffingRequests} from '../../../../components/employer/staffing';
export default async function Page({params}:{params:Promise<{id:string}>}){
 const {id}=await params;return <StaffingRequests id={id}/>;
}
