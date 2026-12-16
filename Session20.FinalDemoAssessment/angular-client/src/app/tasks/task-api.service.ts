import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { CreateTaskRequest, PagedResult, TaskResponse, TaskStatus } from '../core/models';

/** Slide 18: "An API service should centralize Task API calls." Components never build URLs or headers themselves. */
@Injectable({ providedIn: 'root' })
export class TaskApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/api/tasks`;

  /** Slide 19: this.http.get<TaskResponse[]>(`${environment.apiUrl}/api/tasks`), but the API returns a page, not an array. */
  getTasks(options: { status?: TaskStatus; pageNumber?: number; pageSize?: number } = {}): Observable<PagedResult<TaskResponse>> {
    let params = new HttpParams();
    if (options.status) params = params.set('status', options.status);
    if (options.pageNumber) params = params.set('pageNumber', options.pageNumber);
    if (options.pageSize) params = params.set('pageSize', options.pageSize);
    return this.http.get<PagedResult<TaskResponse>>(this.baseUrl, { params });
  }

  getTask(id: number): Observable<TaskResponse> {
    return this.http.get<TaskResponse>(`${this.baseUrl}/${id}`);
  }

  createTask(request: CreateTaskRequest): Observable<TaskResponse> {
    return this.http.post<TaskResponse>(this.baseUrl, request);
  }
}
