# Security matrix (slide 19 + homework)

One row per endpoint: who may call it, and which rule enforces it.
The table below is **generated** by `python3 scripts/security-review.py --markdown` and reflects the attributes in the code.
The "Rule in words" and "Failure" columns are written by hand in the second table.

## Generated from the code

| Method | Path | Access | Notes |
|--------|------|--------|-------|
| POST | `/api/auth/login` | PUBLIC (AllowAnonymous) | rate limited |
| GET | `/api/auth/me` | authenticated |  |
| GET | `/api/tasks` | authenticated |  |
| POST | `/api/tasks` | authenticated |  |
| DELETE | `/api/tasks/{id:int}` | authenticated + policy CanDeleteTask |  |
| GET | `/api/tasks/{id:int}` | authenticated |  |
| PUT | `/api/tasks/{id:int}` | authenticated |  |
| POST | `/api/users` | authenticated + policy CanManageUsers |  |
| POST | `/api/users/{fromUserId:int}/transfer-tasks/{toUserId:int}` | authenticated + policy AdminOnly |  |
| GET | `/api/users/{id:int}` | authenticated |  |
| GET | `/api/users/{id:int}/tasks` | authenticated |  |
| GET | `/health/db` | PUBLIC (minimal API, no RequireAuthorization) |  |

## Rules in words

| Endpoint | Who passes | Rule in words | Wrong caller gets |
|----------|-----------|---------------|-------------------|
| `POST /api/auth/login` | everyone | public, but limited to 5 attempts / minute / IP (`login` rate-limit policy) | 401 bad credentials, 429 too many attempts |
| `GET /api/auth/me` | any logged-in user | valid token | 401 |
| `GET /api/tasks`, `GET /api/tasks/{id}` | any logged-in user | valid token | 401 |
| `POST /api/tasks` | any logged-in user | valid token; creating for **another** user needs `tasks.update.any` (checked in `TaskService`) | 401 / 403 |
| `PUT /api/tasks/{id}` | owner, or holder of `tasks.update.any` (Admin, Manager) | resource rule in `TaskService`, not an attribute | 401 / 403 |
| `DELETE /api/tasks/{id}` | holder of `tasks.delete` (Admin by default) | policy `CanDeleteTask` (`DeletePolicyMode` = `Permission`, or `Role` = Admin only) | 401 / 403 |
| `GET /api/users/{id}`, `GET /api/users/{id}/tasks` | any logged-in user | valid token | 401 |
| `POST /api/users` | holder of `users.manage` (Admin) | policy `CanManageUsers` | 401 / 403 |
| `POST /api/users/{from}/transfer-tasks/{to}` | Admin | policy `AdminOnly` (role) | 401 / 403 |
| `GET /health/db` | everyone | public on purpose: returns only up/down, no data | - |

## Role, permission and policy

| Term | Question it answers | Where it lives |
|------|--------------------|----------------|
| Role | What *kind* of user is this? | `role` claim (Admin / Manager / User) |
| Permission | What exactly may they *do*? | `permission` claims, filled from `Security:RolePermissions` in appsettings when the token is issued |
| Policy | What does this *endpoint* require? | named rule in `Program.cs` (`AddPolicy`), used as `[Authorize(Policy = ...)]` |

Controllers name a policy; the policy checks a permission; configuration maps roles to permissions. Changing who may delete a task is a **config** change, not a code change.

## Known gaps (also in README "Known limits")

- Row-level rules ("only the owner") cannot be an attribute because the owner is only known after loading the row, so they live in `TaskService`.
- `GET /api/users/{id}` is open to every logged-in user. Decide whether that is acceptable for your data.
- Permissions are copied into the token, so a role change applies only after the token expires (15 minutes).
