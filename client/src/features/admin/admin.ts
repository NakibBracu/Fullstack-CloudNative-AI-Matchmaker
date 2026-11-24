import { Component, inject, OnInit } from '@angular/core';
import { AccountService } from '../../core/services/account-service';
import { UserManagement } from "./user-management/user-management";
import { PhotoManagement } from "./photo-management/photo-management";
import { SupportManagement } from './support-management/support-management';
import { RefundManagementComponent } from './refund-management/refund-management';
import { AdminDashboard } from './admin-dashboard/admin-dashboard';
import { VideoManagement } from './video-management/video-management';
// Import your new component


@Component({
  selector: 'app-admin',
  // Add it to the imports array
  imports: [UserManagement, PhotoManagement, SupportManagement, RefundManagementComponent, AdminDashboard, VideoManagement],
  templateUrl: './admin.html',
  styleUrl: './admin.css'
})
export class Admin implements OnInit{
  protected accountService = inject(AccountService);
  activeTab = 'dashboard'; // Changed default tab to dashboard

  tabs = [
    {label: 'Dashboard', value: 'dashboard'},
    {label: 'Photo moderation', value: 'photos'},
    {label: 'User management', value: 'roles'},
    {label: 'Support tickets', value: 'support'},
    {label: 'Refunds', value: 'refunds'}, // <-- ADDED TAB
    {label: 'Demo videos', value: 'videos'}
  ]

  ngOnInit(): void {
    const roles = this.accountService.currentUser()?.roles;
    
    // If they are a Moderator but NOT an Admin, default to photos
    if (roles?.includes('Moderator') && !roles?.includes('Admin')) {
      this.activeTab = 'photos';
    }
  }

  setTab(tab: string) {
    this.activeTab = tab;
  }
}