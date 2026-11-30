import { HttpErrorResponse } from '@angular/common/http';
import { Component, Input, OnDestroy, signal } from '@angular/core';
import { inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService, JobView, Work } from '../api.service';

interface Message {
  role: 'bot' | 'user';
  text?: string;
  imageUrl?: string;
  similar?: Work[];
  error?: boolean;
}

@Component({
  selector: 'app-chat',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './chat.component.html',
  styleUrl: './chat.component.scss'
})
export class ChatComponent implements OnDestroy {
  @Input() designerName = '';
  private api = inject(ApiService);

  readonly maxLength = 500;
  readonly examples = [
    'חתונה בגן בצבעי ורוד ולבן עם הרבה פרחים',
    'בת מצווה בסגנון בוהו עם פמפס ופרחים יבשים',
    'ערב חינה צבעוני עם פנסים וכריות',
    'כנס חברה מודרני עם תאורה כחולה'
  ];

  messages = signal<Message[]>([{
    role: 'bot',
    text: 'שלום! ספרו לי איזה אירוע אתם מתכננים, באיזה צבעים וסגנון, ואיפה הוא מתקיים. אכין לכם הדמיה.'
  }]);
  input = '';
  busy = signal(false);
  status = signal('');
  lastDescription = signal('');
  lastImage = signal('');

  leadName = '';
  leadContact = '';
  leadState = signal<'idle' | 'sending' | 'sent'>('idle');
  leadError = signal('');

  private timer?: ReturnType<typeof setTimeout>;

  ngOnDestroy() { clearTimeout(this.timer); }

  useExample(t: string) { this.input = t; }

  send() {
    const text = this.input.trim();
    if (this.busy() || text.length < 5) return;
    this.push({ role: 'user', text });
    this.input = '';
    this.lastDescription.set(text);
    this.lastImage.set('');
    this.leadState.set('idle');
    this.busy.set(true);
    this.status.set('שולחים את הבקשה…');

    this.api.visualize(text).subscribe({
      next: r => this.poll(r.jobId),
      error: (e: HttpErrorResponse) => this.fail(e.error?.error ?? 'לא הצלחנו לשלוח את הבקשה. נסו שוב בעוד רגע.')
    });
  }

  private poll(id: string) {
    this.api.job(id).subscribe({
      next: (j: JobView) => {
        if (j.status === 'done' && j.imageUrl) {
          this.busy.set(false);
          this.status.set('');
          this.lastImage.set(j.imageUrl);
          this.push({ role: 'bot', text: 'הנה ההדמיה שלכם:', imageUrl: j.imageUrl, similar: j.similar });
        } else if (j.status === 'failed') {
          this.fail(j.error ?? 'יצירת ההדמיה נכשלה');
        } else {
          this.status.set(j.status === 'queued' && j.position > 1
            ? `מקומכם בתור: ${j.position}. ההדמיה תתחיל בקרוב…`
            : 'מעצבים לכם את האירוע… זה לוקח בערך דקה');
          this.timer = setTimeout(() => this.poll(id), 3000);
        }
      },
      error: () => this.fail('איבדנו את החיבור לשרת. נסו שוב.')
    });
  }

  private fail(msg: string) {
    this.busy.set(false);
    this.status.set('');
    this.push({ role: 'bot', text: msg, error: true });
  }

  sendLead() {
    this.leadError.set('');
    if (!this.leadName.trim() || !this.leadContact.trim()) {
      this.leadError.set('נא למלא שם וטלפון/אימייל');
      return;
    }
    this.leadState.set('sending');
    this.api.sendLead({
      name: this.leadName, contact: this.leadContact,
      description: this.lastDescription(), imageUrl: this.lastImage()
    }).subscribe({
      next: () => {
        this.leadState.set('sent');
        this.push({ role: 'bot', text: `תודה ${this.leadName.trim()}! הפרטים וההדמיה נשלחו${this.designerName ? ' אל ' + this.designerName : ''}, ונחזור אליכם בקרוב.` });
      },
      error: (e: HttpErrorResponse) => {
        this.leadState.set('idle');
        this.leadError.set(e.status === 429 ? 'ניסיונות רבים מדי, נסו שוב מאוחר יותר' : (e.error?.error ?? 'השליחה נכשלה'));
      }
    });
  }

  private push(m: Message) {
    this.messages.update(list => [...list, m]);
    setTimeout(() => document.getElementById('chat-end')?.scrollIntoView({ behavior: 'smooth', block: 'nearest' }));
  }
}
