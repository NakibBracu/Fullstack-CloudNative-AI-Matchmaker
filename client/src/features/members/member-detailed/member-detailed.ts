import { Component, computed, inject, OnInit, signal } from '@angular/core';
import {
  ActivatedRoute,
  NavigationEnd,
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
} from '@angular/router';
import { filter } from 'rxjs';
import { Member } from '../../../types/member';
import { AgePipe } from '../../../core/pipes/age-pipe';
import { AccountService } from '../../../core/services/account-service';
import { MemberService } from '../../../core/services/member-service';
import { PresenceService } from '../../../core/services/presence-service';
import { LikesService } from '../../../core/services/likes-service';

@Component({
  selector: 'app-member-detailed',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, AgePipe],
  templateUrl: './member-detailed.html',
  styleUrl: './member-detailed.css',
})
export class MemberDetailed implements OnInit {
  private route = inject(ActivatedRoute);
  private accountServie = inject(AccountService);
  protected presenceService = inject(PresenceService);
  protected memberService = inject(MemberService);
  private router = inject(Router);
  private routeId = signal<string | null>(null);
  protected title = signal<string | undefined>('Profile');
  protected isCurrentUser = computed(() => {
    return this.accountServie.currentUser()?.id === this.routeId(); // Check if the current user is the same as the member being viewed
  });
  protected likeService = inject(LikesService);
  protected hasliked = computed(() => this.likeService.likeIds().includes(this.routeId()!)); // Check if the current user has liked the member being viewed here ! means overrride the null check because we know that the routeId will be set before this is called

  constructor() {
    // Get the route id from the route params and set it to the signal
    // This is needed because the route params are not available in the constructor, but they are available in the ngOnInit lifecycle hook. However, we want to set the routeId signal as soon as possible, so we use the constructor to set it.
    this.route.paramMap.subscribe((params) => {
      this.routeId.set(params.get('id'));
    });
  }

  ngOnInit(): void {
    this.title.set(this.route.firstChild?.snapshot?.title);

    this.router.events.pipe(filter((event) => event instanceof NavigationEnd)).subscribe({
      next: () => {
        this.title.set(this.route.firstChild?.snapshot?.title);
      },
    });
  }
}
