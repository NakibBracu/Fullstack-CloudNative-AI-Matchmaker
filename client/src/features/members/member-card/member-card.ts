import { Component, computed, inject, input, output } from '@angular/core';
import { Member } from '../../../types/member';
import { RouterLink } from '@angular/router';
import { AgePipe } from '../../../core/pipes/age-pipe';
import { LikesService } from '../../../core/services/likes-service';
import { PresenceService } from '../../../core/services/presence-service';

@Component({
  selector: 'app-member-card',
  imports: [RouterLink,AgePipe],
  templateUrl: './member-card.html',
  styleUrl: './member-card.css',
})
export class MemberCard {
  member = input.required<Member>();
  likeToggled = output<Member>(); // 2. Declare the output event
  private likeService = inject(LikesService);
  private presenceService = inject(PresenceService);
  protected hasliked = computed(() => this.likeService.likeIds().includes(this.member().id));
  protected isOnline = computed(() => this.presenceService.onlineUsers().includes(this.member().id));// checks if the member is online by checking if their id is in the list of online users

  toggleLike(event: Event){
    event.stopPropagation();//prevent routerlink from firing
    this.likeService.toggleLike(this.member().id)
    this.likeToggled.emit(this.member());
  }

}
