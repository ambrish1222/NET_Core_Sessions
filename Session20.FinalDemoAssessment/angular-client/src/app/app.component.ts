import { Component } from '@angular/core';
import { TaskListComponent } from './tasks/task-list.component';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [TaskListComponent],
  template: `<h1>TaskMaster</h1><app-task-list />`
})
export class AppComponent {}
