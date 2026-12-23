import { Suspense } from 'react';
import { Loading } from '@/components/ui';
import JobsExplorer from './explorer';

export const metadata = { title: 'استكشف الوظائف' };
export default function JobsPage() {
  return <Suspense fallback={<Loading />}><JobsExplorer /></Suspense>;
}
