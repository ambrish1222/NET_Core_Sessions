import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiFailure } from '../core/error.interceptor';
import { AuthService } from '../core/auth.service';
import { TaskResponse } from '../core/models';
import { TaskApiService } from './task-api.service';

/**
 * Exercise 3 (slide 24), all in one screen: log in, list the tasks (GET), create one from a form (POST),
 * show validation errors, handle 401/403. Standalone component, signals, reactive forms.
 */
@Component({
  selector: 'app-task-list',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    @if (!auth.isLoggedIn()) {
      <h2>Log in</h2>
      <form [formGroup]="loginForm" (ngSubmit)="login()">
        <label>Username <input formControlName="username" autocomplete="username" /></label>
        <label>Password <input type="password" formControlName="password" autocomplete="current-password" /></label>
        <button type="submit" [disabled]="loginForm.invalid">Log in</button>
      </form>
    } @else {
      <p>Logged in as {{ auth.user()?.name }} ({{ auth.user()?.role }}) <button (click)="logout()">Log out</button></p>

      <h2>New task</h2>
      <form [formGroup]="taskForm" (ngSubmit)="create()">
        <label>Title <input formControlName="title" maxlength="200" /></label>
        @if (fieldError('title'); as message) { <span class="error">{{ message }}</span> }
        <label>Priority
          <select formControlName="priority">
            <option>Low</option><option>Medium</option><option>High</option>
          </select>
        </label>
        <button type="submit">Create</button>
      </form>

      <h2>Tasks</h2>
      <ul>
        @for (task of tasks(); track task.id) {
          <li>#{{ task.id }} {{ task.title }} <em>({{ task.status }}, {{ task.priority }})</em></li>
        } @empty {
          <li>No tasks yet.</li>
        }
      </ul>
    }

    @if (failure(); as f) {
      <p class="error" role="alert">
        {{ f.message }}
        @if (f.traceId) { <small>Reference: {{ f.traceId }}</small> }
      </p>
    }
  `,
  styles: [`
    form { display: grid; gap: .5rem; max-width: 24rem; margin-bottom: 1rem; }
    .error { color: #b00020; }
  `]
})
export class TaskListComponent {
  protected readonly auth = inject(AuthService);
  private readonly api = inject(TaskApiService);
  private readonly fb = inject(FormBuilder);

  protected readonly tasks = signal<TaskResponse[]>([]);
  protected readonly failure = signal<ApiFailure | null>(null);

  protected readonly loginForm = this.fb.nonNullable.group({
    username: ['', Validators.required],
    password: ['', Validators.required]
  });

  // The Validators mirror the API's rules for a quicker answer. They do NOT replace the API's validation (slide 18).
  protected readonly taskForm = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    priority: ['Medium' as 'Low' | 'Medium' | 'High']
  });

  login(): void {
    this.failure.set(null);
    this.auth.login(this.loginForm.getRawValue()).subscribe({
      next: () => { this.loginForm.reset(); this.load(); },
      error: (f: ApiFailure) => this.failure.set(f)
    });
  }

  logout(): void {
    this.auth.logout();
    this.tasks.set([]);
  }

  load(): void {
    this.api.getTasks({ pageSize: 20 }).subscribe({
      next: page => this.tasks.set(page.items),
      error: (f: ApiFailure) => this.failure.set(f)
    });
  }

  create(): void {
    this.failure.set(null);
    this.api.createTask(this.taskForm.getRawValue()).subscribe({
      next: () => { this.taskForm.reset({ title: '', priority: 'Medium' }); this.load(); },
      error: (f: ApiFailure) => this.failure.set(f)      // 400: f.fieldErrors has the API's messages per field
    });
  }

  /** The API's message for a field (ProblemDetails "errors" keys are as the API names them, e.g. "Title"). */
  protected fieldError(field: string): string | null {
    const errors = this.failure()?.fieldErrors ?? {};
    const key = Object.keys(errors).find(k => k.toLowerCase() === field.toLowerCase());
    return key ? errors[key][0] : null;
  }
}
