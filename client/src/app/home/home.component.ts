import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, Category, Profile, Work } from '../api.service';
import { ChatComponent } from '../chat/chat.component';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [ChatComponent, RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.scss'
})
export class HomeComponent implements OnInit {
  private api = inject(ApiService);

  profile = signal<Profile | null>(null);
  categories = signal<Category[]>([]);
  works = signal<Work[]>([]);
  filter = signal<string>('');
  lightbox = signal<Work | null>(null);
  menuOpen = signal(false);

  visible = computed(() => {
    const f = this.filter();
    return f ? this.works().filter(w => w.categoryId === f) : this.works();
  });

  whatsappLink = computed(() => {
    const p = this.profile();
    return p?.whatsapp ? `https://wa.me/${p.whatsapp.replace(/\D/g, '')}` : '';
  });

  ngOnInit() {
    this.api.profile().subscribe(p => {
      this.profile.set(p);
      const root = document.documentElement.style;
      if (p.primaryColor) root.setProperty('--primary', p.primaryColor);
      if (p.accentColor) root.setProperty('--accent', p.accentColor);
      document.title = p.name;
    });
    this.api.categories().subscribe(c => this.categories.set(c));
    this.api.works().subscribe(w => this.works.set(w));
  }

  categoryName(id: string) { return this.categories().find(c => c.id === id)?.name ?? ''; }
  scrollTo(id: string) {
    this.menuOpen.set(false);
    document.getElementById(id)?.scrollIntoView({ behavior: 'smooth' });
  }
}
