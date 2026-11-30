import { HttpClient, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';

export interface Profile {
  name: string; tagline: string; about: string; phone: string; email: string;
  whatsapp: string; instagram: string; city: string; stylePrompt: string;
  primaryColor: string; accentColor: string;
}
export interface Category { id: string; name: string; promptKeyword: string; keywords: string[]; }
export interface Work {
  id: string; title: string; description: string; categoryId: string;
  tags: string[]; imageUrl: string; createdAt: string;
}
export interface Lead {
  id: string; name: string; contact: string; description: string;
  imageUrl: string; createdAt: string; handled: boolean;
}
export interface JobView {
  id: string; status: 'queued' | 'processing' | 'done' | 'failed';
  position: number; imageUrl: string | null; error: string | null; similar: Work[];
}

const TOKEN_KEY = 'admin_token';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);
  readonly token = signal<string | null>(sessionStorage.getItem(TOKEN_KEY));

  profile(): Observable<Profile> { return this.http.get<Profile>('/api/profile'); }
  categories(): Observable<Category[]> { return this.http.get<Category[]>('/api/categories'); }
  works(category?: string): Observable<Work[]> {
    return this.http.get<Work[]>('/api/works', { params: category ? { category } : {} });
  }

  visualize(description: string): Observable<{ jobId: string }> {
    return this.http.post<{ jobId: string }>('/api/chat/visualize', { description });
  }
  job(id: string): Observable<JobView> { return this.http.get<JobView>(`/api/chat/jobs/${id}`); }
  sendLead(body: { name: string; contact: string; description: string; imageUrl: string }) {
    return this.http.post<{ ok: boolean }>('/api/leads', body);
  }

  // admin
  login(password: string): Observable<{ token: string }> {
    return this.http.post<{ token: string }>('/api/admin/login', { password });
  }
  setToken(t: string | null) {
    if (t) sessionStorage.setItem(TOKEN_KEY, t); else sessionStorage.removeItem(TOKEN_KEY);
    this.token.set(t);
  }
  saveProfile(p: Profile) { return this.http.put<Profile>('/api/admin/profile', p); }
  addWork(form: FormData) { return this.http.post<Work>('/api/admin/works', form); }
  updateWork(id: string, body: { title: string; description: string; categoryId: string; tags: string }) {
    return this.http.put<Work>(`/api/admin/works/${id}`, body);
  }
  deleteWork(id: string) { return this.http.delete(`/api/admin/works/${id}`); }
  addCategory(c: { name: string; promptKeyword: string; keywords: string[] }) {
    return this.http.post<Category>('/api/admin/categories', c);
  }
  deleteCategory(id: string) { return this.http.delete(`/api/admin/categories/${id}`); }
  leads(): Observable<Lead[]> { return this.http.get<Lead[]>('/api/admin/leads'); }
  setHandled(id: string, handled: boolean) {
    return this.http.put(`/api/admin/leads/${id}/handled`, { handled });
  }
}

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const token = inject(ApiService).token();
  return next(token && req.url.startsWith('/api/admin')
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req);
};
