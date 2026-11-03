import { Component, inject, input, output } from '@angular/core';
import { SidebarService } from '../../core/services/core/services/sidebar-service';
import { RouterLink, RouterLinkActive } from '@angular/router';

@Component({
  selector: 'app-sidebar',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './sidebar.html',
  styleUrl: './sidebar.css'
})
export class Sidebar {
// Inject the service to read the signal
  sidebarService = inject(SidebarService);
  // Define the input to receive state from app.html
  isOpen = input<boolean>(false);
  
  // Define the output to tell app.html to close the sidebar
  closeSidebar = output<void>();
}
