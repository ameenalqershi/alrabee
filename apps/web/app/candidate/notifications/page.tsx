'use client';
import { NotificationsPage } from '@/components/notifications';
export default function CandidateNotifications() {
  return <NotificationsPage linkFor={n => (n.applicationId ? `/candidate/applications/${n.applicationId}` : null)} />;
}
