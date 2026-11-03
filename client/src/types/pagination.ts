export type Pagination = {
    currentPage : number;
    pageSize : number;
    totalCount : number;
    totalPages : number;
}


export type PaginatedResult<T> = {
    items : T[];
    metadata : Pagination;
}

export interface CursorPaginatedResult<T> {
  nextCursor: string | null;
  items: T[];
}

// types/member.ts (or a new types/admin.ts)
export interface PhotoForApprovalDto {
  id: number;
  url: string;
  memberId: string;
  displayName?: string;
}