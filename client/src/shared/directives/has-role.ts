import { Directive, inject, Input, OnInit, TemplateRef, ViewContainerRef } from '@angular/core';
import { AccountService } from '../../core/services/account-service';

@Directive({
  selector: '[appHasRole]',
})
export class HasRole implements OnInit {
  @Input() appHasRole: string[] = [];
  private accountService = inject(AccountService);
  private viewContainerRef = inject(ViewContainerRef);
  private templateRef = inject(TemplateRef);

  ngOnInit(): void {
    // Check if the current user has any of the roles specified in the appHasRole input
    // If the user has the role, render the template; otherwise, clear the view container
    // Use the some() method to check if any role in the user's roles matches any role in the appHasRole array
    // Use the includes() method to check if the user's roles include any of the roles specified in the appHasRole input
    // If the user has the role, create an embedded view of the template; otherwise, clear the view container
    if (this.accountService.currentUser()?.roles?.some((r) => this.appHasRole.includes(r))) {
      this.viewContainerRef.createEmbeddedView(this.templateRef);
    } else {
      this.viewContainerRef.clear();
    }
  }
}
