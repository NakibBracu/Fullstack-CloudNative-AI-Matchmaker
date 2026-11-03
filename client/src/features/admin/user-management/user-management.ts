import { Component, ElementRef, inject, OnInit, signal, ViewChild, viewChild } from '@angular/core';
import { AdminService } from '../../../core/services/admin-service';
import { User } from '../../../types/user';

@Component({
  selector: 'app-user-management',
  imports: [],
  templateUrl: './user-management.html',
  styleUrl: './user-management.css',
})
export class UserManagement implements OnInit {
  @ViewChild('rolesModal') rolesModal!: ElementRef<HTMLDialogElement>; //In Admin Element UserManagement is used. So, UserManagement is a child component of Admin.
  private adminService = inject(AdminService);
  protected users = signal<User[]>([]);
  protected availableRoles = ['Admin', 'Moderator', 'Member'];
  protected selectedUser: User | null = null;

  ngOnInit(): void {
    this.getUsersWithRoles();
  }

  getUsersWithRoles() {
    this.adminService.getUsersWithRoles().subscribe({
      next: (users) => {
        users.sort((a, b) => a.email.localeCompare(b.email));
        this.users.set(users);
        //console.log(users);
      },
      error: (error) => {
        console.error('Error fetching users with roles:', error);
      },
    });
  }

  openRolesModal(user: User) {
    //this user should be passed from Admin component to UserManagement component. So, in Admin component, we will have a button to open the modal dialog for editing roles of the selected user. When the button is clicked, the openRolesModal method will be called with the selected user as an argument.
    this.selectedUser = user; //Set the selected user to the user passed as an argument.
    this.rolesModal.nativeElement.showModal(); //Open the modal dialog for editing roles of the selected user.
  }

  toggleRole(event: Event, role: string) {
    if (!this.selectedUser) return;
    const isChecked = (event.target as HTMLInputElement).checked; //Check if the checkbox is checked or unchecked.
    if (isChecked) {
      this.selectedUser.roles.push(role); //If checked, add the role to the selected user's roles array.
    } else {
      this.selectedUser.roles = this.selectedUser.roles.filter((r) => r !== role); //If unchecked, remove the role from the selected user's roles array.
    }
  }

  updateRoles() {
    if (!this.selectedUser) return;
    this.adminService.updateUserRoles(this.selectedUser.id, this.selectedUser.roles).subscribe({
      next: (updatedRoles) => {
       this.users.update(users => users.map(u => {if (u.id === this.selectedUser?.id) { u.roles = updatedRoles; } return u;}));
       this.rolesModal.nativeElement.close(); //Close the modal dialog after updating the roles.
      },
      error: (error) => {
        console.error('Error updating user roles:', error);
      },
    });
  }
}
