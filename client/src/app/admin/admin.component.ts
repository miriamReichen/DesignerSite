import { HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService, Category, Lead, Profile, Work } from '../api.service';

type Tab = 'works' | 'categories' | 'profile' | 'leads';

@Component({
  selector: 'app-admin',
  standalone: true,
  imports: [FormsModule, RouterLink, DatePipe],
  templateUrl: './admin.component.html',
  styleUrl: './admin.component.scss'
})
export class AdminComponent implements OnInit {
  api = inject(ApiService);

  password = '';
  loginError = signal('');
  tab = signal<Tab>('works');
  message = signal('');
  errorMsg = signal('');

  works = signal<Work[]>([]);
  categories = signal<Category[]>([]);
  leads = signal<Lead[]>([]);
  profile = signal<Profile | null>(null);

  // new work form
  newTitle = ''; newDescription = ''; newCategory = ''; newTags = '';
  newFile: File | null = null;
  // editing
  editing = signal<Work | null>(null);
  editTags = '';
  // new category
  catName = ''; catKeyword = ''; catWords = '';

  ngOnInit() { if (this.api.token()) this.load(); }

  login() {
    this.loginError.set('');
    this.api.login(this.password).subscribe({
      next: r => { this.api.setToken(r.token); this.password = ''; this.load(); },
      error: (e: HttpErrorResponse) => this.loginError.set(
        e.status === 401 ? 'סיסמה שגויה' : e.status === 429 ? 'יותר מדי ניסיונות, נסו שוב מאוחר יותר' : 'שגיאה בהתחברות')
    });
  }

  logout() { this.api.setToken(null); }

  private load() {
    this.api.profile().subscribe(p => this.profile.set(p));
    this.api.categories().subscribe(c => { this.categories.set(c); if (!this.newCategory && c.length) this.newCategory = c[0].id; });
    this.api.works().subscribe(w => this.works.set(w));
    this.api.leads().subscribe({ next: l => this.leads.set(l), error: e => this.onError(e) });
  }

  private onError(e: HttpErrorResponse) {
    if (e.status === 401) { this.api.setToken(null); return; }
    this.flash(e.error?.error ?? 'הפעולה נכשלה', true);
  }
  private flash(text: string, isError = false) {
    (isError ? this.errorMsg : this.message).set(text);
    (isError ? this.message : this.errorMsg).set('');
    setTimeout(() => (isError ? this.errorMsg : this.message).set(''), 4000);
  }

  categoryName(id: string) { return this.categories().find(c => c.id === id)?.name ?? id; }

  onFile(ev: Event) { this.newFile = (ev.target as HTMLInputElement).files?.[0] ?? null; }

  addWork() {
    if (!this.newTitle.trim() || !this.newFile) { this.flash('נדרשים כותרת ותמונה', true); return; }
    const fd = new FormData();
    fd.append('title', this.newTitle);
    fd.append('description', this.newDescription);
    fd.append('categoryId', this.newCategory);
    fd.append('tags', this.newTags);
    fd.append('image', this.newFile);
    this.api.addWork(fd).subscribe({
      next: w => {
        this.works.update(l => [w, ...l]);
        this.newTitle = this.newDescription = this.newTags = ''; this.newFile = null;
        (document.getElementById('file') as HTMLInputElement).value = '';
        this.flash('העבודה נוספה');
      },
      error: e => this.onError(e)
    });
  }

  startEdit(w: Work) { this.editing.set({ ...w }); this.editTags = w.tags.join(', '); }

  saveEdit() {
    const w = this.editing();
    if (!w) return;
    this.api.updateWork(w.id, { title: w.title, description: w.description, categoryId: w.categoryId, tags: this.editTags }).subscribe({
      next: u => { this.works.update(l => l.map(x => x.id === u.id ? u : x)); this.editing.set(null); this.flash('נשמר'); },
      error: e => this.onError(e)
    });
  }

  removeWork(w: Work) {
    if (!confirm(`למחוק את "${w.title}"?`)) return;
    this.api.deleteWork(w.id).subscribe({
      next: () => { this.works.update(l => l.filter(x => x.id !== w.id)); this.flash('נמחק'); },
      error: e => this.onError(e)
    });
  }

  addCategory() {
    if (!this.catName.trim()) return;
    this.api.addCategory({
      name: this.catName, promptKeyword: this.catKeyword || this.catName,
      keywords: this.catWords.split(',').map(s => s.trim()).filter(Boolean)
    }).subscribe({
      next: c => { this.categories.update(l => [...l, c]); this.catName = this.catKeyword = this.catWords = ''; this.flash('הקטגוריה נוספה'); },
      error: e => this.onError(e)
    });
  }

  removeCategory(c: Category) {
    if (!confirm(`למחוק את הקטגוריה "${c.name}"?`)) return;
    this.api.deleteCategory(c.id).subscribe({
      next: () => { this.categories.update(l => l.filter(x => x.id !== c.id)); this.flash('נמחקה'); },
      error: e => this.onError(e)
    });
  }

  saveProfile() {
    const p = this.profile();
    if (!p) return;
    this.api.saveProfile(p).subscribe({ next: () => this.flash('הפרטים נשמרו'), error: e => this.onError(e) });
  }

  toggleHandled(l: Lead) {
    this.api.setHandled(l.id, !l.handled).subscribe({
      next: () => this.leads.update(list => list.map(x => x.id === l.id ? { ...x, handled: !l.handled } : x)),
      error: e => this.onError(e)
    });
  }

  get openLeads() { return this.leads().filter(l => !l.handled).length; }
}
