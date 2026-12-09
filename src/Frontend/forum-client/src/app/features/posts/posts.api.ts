import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

// Mirrors Forum.Discussions.Api's openapi.json (ListPosts, CreatePost), reached through the BFF.
export interface PostSummary {
  id: string;
  authorId: string;
  authorName: string;
  content: string;
  createdAt: string; // ISO 8601
}

export interface PostsPage {
  items: PostSummary[];
  nextCursor: string | null; // null on the last page
}

export interface CreatePostResponse {
  id: string;
}

export const PAGE_SIZE = 20;

@Injectable({ providedIn: 'root' })
export class PostsApi {
  private readonly http = inject(HttpClient);

  // One page, newest first. before: the previous page's nextCursor; omit it for the first page.
  list(before?: string, limit = PAGE_SIZE): Observable<PostsPage> {
    let params = new HttpParams().set('limit', limit);
    if (before) params = params.set('before', before);
    return this.http.get<PostsPage>('/api/posts', { params });
  }

  create(content: string): Observable<CreatePostResponse> {
    return this.http.post<CreatePostResponse>('/api/posts', { content });
  }
}
