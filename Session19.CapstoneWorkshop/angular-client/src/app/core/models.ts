// Slides 9-10 and 19: the TypeScript twin of the API's DTOs. Keep them in step with the OpenAPI document
// (Swagger UI, /swagger/v1/swagger.json). A generator such as openapi-typescript can produce these from the document.

export type TaskPriority = 'Low' | 'Medium' | 'High';
export type TaskStatus = 'Pending' | 'InProgress' | 'Completed';

export interface TaskResponse {
  id: number;
  title: string;
  status: TaskStatus;
  priority: TaskPriority;
  description: string | null;
  dueDate: string | null;
  createdAt: string;
  updatedAt: string | null;       // Session 19: set by the server on every update
  createdByUserId: number | null; // Session 19: taken from the token, never sent by the client
  userId: number | null;
  rowVersion: string;
}

export interface CreateTaskRequest {
  title: string;
  priority: TaskPriority;
  description?: string | null;
  dueDate?: string | null;
}

export interface PagedResult<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface LoginRequest {
  username: string;
  password: string;
}

export interface LoginResponse {
  accessToken: string;
  tokenType: string;
  expiresAtUtc: string;
  expiresInSeconds: number;
  user: { id: number; name: string; role: string };
}

/** The API's one error format (RFC 9457 ProblemDetails). Validation failures also carry `errors`. */
export interface ApiProblem {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}
