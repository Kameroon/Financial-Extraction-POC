import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet],
  template: `
    <header class="app-header">
      <div class="container py-2 flex align-items-center">
        <i class="pi pi-wallet mr-2" style="font-size: 1.5rem; color: white;"></i>
        <span class="logo-text">FinTrack 2026</span>
      </div>
    </header>
    <main>
      <router-outlet></router-outlet>
    </main>
    
    <style>
      .app-header {
        background: linear-gradient(90deg, #1e3a8a 0%, #3b82f6 100%);
        padding: 0.5rem 0;
        box-shadow: 0 2px 4px rgba(0,0,0,0.1);
      }
      .logo-text {
        color: white;
        font-size: 1.25rem;
        font-weight: bold;
        letter-spacing: 0.05em;
      }
      .py-2 { padding-top: 0.5rem; padding-bottom: 0.5rem; }
      .mr-2 { margin-right: 0.5rem; }
    </style>
  `
})
export class AppComponent {
  title = 'financial-management-ui';
}
