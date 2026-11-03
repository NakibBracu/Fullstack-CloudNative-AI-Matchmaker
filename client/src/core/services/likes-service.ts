import { inject, Injectable, signal } from '@angular/core';
import { environment } from '../../environments/environment';
import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Member } from '../../types/member';
import { PaginatedResult } from '../../types/pagination';

@Injectable({
  providedIn: 'root'
})
export class LikesService {
  private baseUrl = environment.apiUrl;
  private http = inject(HttpClient);
  likeIds = signal<string[]>([]);

  // Track active requests to prevent spam-clicking the same profile
  private activeRequests = new Set<string>();

  toggleLike(targetMemberId: string) {
    // 1. Check the lock: If we are already processing a like for this user, do nothing.
    if (this.activeRequests.has(targetMemberId)) return;

    // 2. Lock it: Add the member ID to the active requests set
    this.activeRequests.add(targetMemberId);

    // 3. Generate the idempotency key
    const idempotencyKey = crypto.randomUUID();
    const options = {
      headers: new HttpHeaders({
        'Idempotency-Key': idempotencyKey
      })
    };
    
    return this.http.post(`${this.baseUrl}likes/${targetMemberId}`, {}, options).subscribe({
      next: () => {
        if (this.likeIds().includes(targetMemberId)) { // unlike
          this.likeIds.update(ids => ids.filter(x => x !== targetMemberId));
        } else { // like
          this.likeIds.update(ids => [...ids, targetMemberId]);
        }
      },
      error: (err) => {
        console.error('Error toggling like', err);
      },
      // 4. Release the lock: Remove the member ID from the set whether it succeeds or fails
      complete: () => {
        this.activeRequests.delete(targetMemberId);
      }
    });
  }

  getLikes(predicate: string, pageNumber: number,pageSize: number){
    let params = new HttpParams();

    params = params.append('predicate', predicate);
    params = params.append('pageNumber', pageNumber);
    params = params.append('pageSize', pageSize);

    return this.http.get<PaginatedResult<Member>>(this.baseUrl+'likes', {params});

  }

  getLikeIds(){
    return this.http.get<string[]>(this.baseUrl+'likes/list').subscribe({
      next: ids => this.likeIds.set(ids)
    })
  }

  clearLikeIds(){
    this.likeIds.set([]);
  }
  
}
