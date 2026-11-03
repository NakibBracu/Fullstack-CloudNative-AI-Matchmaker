import { Component, inject, signal, ViewChild } from '@angular/core';
import { Member, MemberParams } from '../../../types/member';
import { FilterModal } from '../filter-modal/filter-modal';
import { MemberService } from '../../../core/services/member-service';
import { PaginatedResult } from '../../../types/pagination';
import { FormsModule } from '@angular/forms';
import { Paginator } from '../../../shared/paginator/paginator';
import { MemberCard } from '../member-card/member-card';

@Component({
  selector: 'app-ai-match-list',
  imports: [MemberCard, Paginator, FilterModal, FormsModule],
  templateUrl: './ai-match-list.html',
  styleUrl: './ai-match-list.css'
})
export class AiMatchList {
@ViewChild('filterModal') modal!: FilterModal;
  showRecruiterNote = true;
  
  private memberService = inject(MemberService);
  protected paginatedMembers = signal<PaginatedResult<Member> | null>(null);
  protected memberParams = new MemberParams();
  protected searchPrompt = signal<string>(''); // Holds the text from the search box
  protected isSearching = signal<boolean>(false);
  protected remainingSearches = signal<number | null>(null);
  protected errorMessage = signal<string | null>(null);

  // We don't load members on init here, because AI search requires a prompt first!

  searchAiMatches() {
    if (!this.searchPrompt().trim()) return;

    this.isSearching.set(true);
    this.memberParams.prompt = this.searchPrompt();
    this.memberParams.pageNumber = 1; // Reset to first page on new search

    this.loadMatches();
  }

  loadMatches() {
    this.errorMessage.set(null); 
    
    this.memberService.getAiMatches(this.memberParams).subscribe({
      next: (response: any) => {
        // MUST append .body here to pass the actual JSON to your signal
        this.paginatedMembers.set(response.body); 
        
        // Use optional chaining (?.) just to be safe
        const remainingHeader = response.headers?.get('X-Remaining-AI-Searches');       
        if (remainingHeader !== null && remainingHeader !== undefined) {
            this.remainingSearches.set(parseInt(remainingHeader, 10));
        }

        this.isSearching.set(false);
      },
      error: (err) => {
        this.isSearching.set(false);
        const remainingHeader = err.headers?.get('X-Remaining-AI-Searches');
        if (remainingHeader !== null && remainingHeader !== undefined) {
            this.remainingSearches.set(parseInt(remainingHeader, 10));
        }
        if (err.status === 403 || err.status === 502 || err.status === 503) {
           this.errorMessage.set(err.error?.message || "AI matching unavailable.");
        }
      }
    });
  }

  onPageChange(event: {pageNumber: number, pageSize: number}){
    this.memberParams.pageNumber = event.pageNumber;
    this.memberParams.pageSize = event.pageSize;
    this.loadMatches();
  }

  openModal(){
    this.modal.open();
  }

  onFilterChange(data : MemberParams){
    // Keep the current prompt when applying hard filters
    const currentPrompt = this.memberParams.prompt;
    this.memberParams = {...data};
    this.memberParams.prompt = currentPrompt;
    
    if (this.memberParams.prompt) {
      this.loadMatches();
    }
  }

  resetFilters(){
    const currentPrompt = this.memberParams.prompt;
    this.memberParams = new MemberParams();
    this.memberParams.prompt = currentPrompt;
    
    if (this.memberParams.prompt) {
      this.loadMatches();
    }
  }
}
