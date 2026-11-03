import { Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { environment } from '../../environments/environment';
import { EditableMember, Member, MemberParams, Photo } from '../../types/member';
import { AccountService } from './account-service';
import { EMPTY, finalize, map, tap } from 'rxjs';
import { PaginatedResult } from '../../types/pagination';

@Injectable({
  providedIn: 'root',
})
export class MemberService {
  private http = inject(HttpClient);
  private baseUrl = environment.apiUrl;
  private accountService = inject(AccountService);
  
  editMode = signal(false);
  member = signal<Member | null>(null);

  // 1. The Lock Tracker
  private activeRequests = new Set<string>();

  // 2. Helper to generate the idempotency header
  private getIdempotencyOptions() {
    return {
      headers: new HttpHeaders({
        'Idempotency-Key': crypto.randomUUID()
      })
    };
  }

  getMembers(memberParams: MemberParams) {
    let params = new HttpParams();
    params = params.append('pageNumber', memberParams.pageNumber);
    params = params.append('pageSize', memberParams.pageSize);
    params = params.append('minAge', memberParams.minAge);
    params = params.append('maxAge', memberParams.maxAge);
    params = params.append('orderBy', memberParams.orderBy);

    if (memberParams.gender) params = params.append('gender', memberParams.gender);

    return this.http.get<PaginatedResult<Member>>(this.baseUrl + 'members', { params }).pipe(
      tap(() => {
        localStorage.setItem('filters', JSON.stringify(memberParams));
      }),
    );
  }

  getMember(id: string) {
    return this.http.get<Member>(this.baseUrl + 'members/' + id).pipe(
      tap((member: Member) => {
        this.member.set(member);
      }),
    );
  }

  private getHttpOptions() {
    return {
      headers: new HttpHeaders({
        Authorization: 'Bearer ' + this.accountService.currentUser()?.token,
      }),
    };
  }

  getMemberPhotos(id: string) {
    return this.http.get<Photo[]>(this.baseUrl + 'members/' + id + '/photos');
  }

  getMemberUnApprovedPhotos() {
    return this.http.get<Photo[]>(this.baseUrl + 'members' + '/unApprovedphotos');
  }

  // --- METHODS PROTECTED BY BOTH HEADERS & FRONTEND LOCKS ---

  updateMember(member: EditableMember) {
    const lockKey = 'updateMember';
    if (this.activeRequests.has(lockKey)) return EMPTY; // Safely ignore duplicate click
    this.activeRequests.add(lockKey);

    return this.http.put(this.baseUrl + 'members', member, this.getIdempotencyOptions()).pipe(
      finalize(() => this.activeRequests.delete(lockKey)) // Release lock when done or errored
    );
  }

  uploadPhoto(file: File) {
    const lockKey = 'uploadPhoto';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    const formData = new FormData();
    
    // ADD THE THIRD PARAMETER HERE: file.name
    formData.append('file', file, file.name); 
    
    return this.http.post<Photo>(this.baseUrl + 'members/add-photo', formData, this.getIdempotencyOptions()).pipe(
      finalize(() => this.activeRequests.delete(lockKey))
    );
  }

  setMainPhoto(photo: Photo) {
    const lockKey = `setMain_${photo.id}`;
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http.put(this.baseUrl + 'members/set-main-photo/' + photo.id, {}, this.getIdempotencyOptions()).pipe(
      finalize(() => this.activeRequests.delete(lockKey))
    );
  }

  deletePhoto(photoId: Number) {
    const lockKey = `deletePhoto_${photoId}`;
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http.delete(this.baseUrl + 'members/delete-photo/' + photoId, this.getIdempotencyOptions()).pipe(
      finalize(() => this.activeRequests.delete(lockKey))
    );
  }

  deletePhotosbyAdminOrModerator(photoId: Number) {
    const lockKey = `adminDelete_${photoId}`;
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http.delete(this.baseUrl + 'members/admin-delete-photo/' + photoId, this.getIdempotencyOptions()).pipe(
      finalize(() => this.activeRequests.delete(lockKey))
    );
  }

  approvePhotosbyAdminOrModerator(photoId: number) {
    const lockKey = `adminApprove_${photoId}`;
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http.put<{ success: boolean; message: string }>(
      this.baseUrl + 'members/admin-moderator-approve-photo/' + photoId,
      {},
      this.getIdempotencyOptions()
    ).pipe(
      finalize(() => this.activeRequests.delete(lockKey))
    );
  }

  syncToQdrant() {
    const lockKey = 'syncQdrant';
    if (this.activeRequests.has(lockKey)) return EMPTY;
    this.activeRequests.add(lockKey);

    return this.http.post(this.baseUrl + 'members/sync-to-qdrant', {}, this.getIdempotencyOptions()).pipe(
      finalize(() => this.activeRequests.delete(lockKey))
    );
  }

  // ------------------------------------------------

  getAiMatches(memberParams: MemberParams) {
    let params = new HttpParams();
    params = params.append('pageNumber', memberParams.pageNumber);
    params = params.append('pageSize', memberParams.pageSize);
    params = params.append('minAge', memberParams.minAge);
    params = params.append('maxAge', memberParams.maxAge);
    if (memberParams.gender) params = params.append('gender', memberParams.gender);
    if (memberParams.prompt) params = params.append('prompt', memberParams.prompt); 

    // Restore observe: 'response'
    return this.http.get<PaginatedResult<Member>>(this.baseUrl + 'members/ai-matches',
       { observe: 'response', params });
  }
  
}