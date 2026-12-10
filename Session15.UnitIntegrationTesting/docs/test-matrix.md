# Test matrix (Exercise 3, slide 26)

Rows = endpoint, columns = scenario. Each cell names the test that covers it; `-` means "not applicable" and
**GAP** means "not tested yet", so the gaps are visible. `python3 scripts/check-test-matrix.py` verifies that every test
named here really exists in the test project.

`U:` = unit test (`TaskServiceTests`, no database). Everything else is an integration test (`TasksApiTests`,
`AuthenticationTests`, `AuthorizationMatrixTests`, `SecurityBehaviourTests`, `LoginRateLimitTests`).

## Tasks

| Endpoint | Success | Not found | Invalid input | No token (401) | Wrong permission (403) |
|----------|---------|-----------|---------------|----------------|------------------------|
| `GET /api/tasks` | `GetTasks_ReturnsSuccess_WithAPagedBody`, `GetTasks_FiltersByStatus`, `GetTasks_RespectsThePageSize` | - | `GetTasks_ReturnsBadRequest_WhenTheQueryIsInvalid` | `GetTasks_ReturnsUnauthorized_WhenThereIsNoToken` | - |
| `GET /api/tasks/{id}` | `GetById_ReturnsTheTask_WhenItExists`; U: `GetById_ReturnsTask_WhenTaskExists` | `GetById_ReturnsNotFound_WhenTheTaskDoesNotExist`; U: `GetById_ReturnsNull_WhenTaskDoesNotExist` | `GetById_ReturnsNotFound_WhenTheIdIsNotANumber` | `Endpoint_ReturnsTheExpectedStatus_ForTheCaller` (matrix row) | - |
| `POST /api/tasks` | `Create_ReturnsCreated_WithLocationHeader_AndTheTaskIsReadableAfterwards`; U: `Create_BuildsAPendingTaskOwnedByTheCaller_WhenRequestIsValid` | - | `Create_RejectsEmptyTitle_WithBadRequest`, `Create_RejectsTitleLongerThan200Characters`, `Create_RejectsAPriorityThatIsNotInTheEnum`, `Create_RejectsDueDateInThePast`, `Create_RejectsAnOwnerThatDoesNotExist`; U: `Create_RejectsEmptyTitle`, `Create_RejectsDueDateInThePast` | **GAP** (covered for GET only; add a POST row to the matrix) | `Create_ReturnsForbidden_WhenANormalUserCreatesATaskForSomeoneElse`; U: `Create_ThrowsForbidden_WhenCreatingForAnotherUserWithoutPermission` |
| `PUT /api/tasks/{id}` | `Update_ReturnsNoContent_AndPersistsTheChange_WhenTheOwnerUpdates`, `Update_ReturnsNoContent_WhenAManagerUpdatesSomeoneElsesTask`; U: `Update_ChangesTheFields_WhenTheOwnerUpdates` | `Update_ReturnsNotFound_WhenTheTaskDoesNotExist`; U: `Update_ReturnsFalse_WhenTaskDoesNotExist` | `Update_ReturnsBadRequest_WhenTheTitleIsEmpty`; U: `Update_RejectsEmptyTitle` | `Endpoint_ReturnsTheExpectedStatus_ForTheCaller` (matrix row) | `Update_ReturnsForbidden_WhenANormalUserUpdatesSomeoneElsesTask`; U: `Update_ThrowsForbidden_WhenCallerIsNotTheOwnerAndHasNoPermission` |
| `PUT` conflict (409) | `Update_ReturnsConflict_WhenTheRowVersionIsStale`; U: `Update_PropagatesTheConflict_WhenTheRowVersionIsStale` | - | - | - | - |
| `DELETE /api/tasks/{id}` | `Delete_ReturnsNoContent_AndTheTaskIsGone_WhenAnAdminDeletes`; U: `Delete_ReturnsTrue_AndCallsTheRepositoryOnce_WhenTaskExists` | `Delete_ReturnsNotFound_WhenAnAdminDeletesAMissingTask`; U: `Delete_ReturnsFalse_WhenTaskDoesNotExist` | - | `Endpoint_ReturnsTheExpectedStatus_ForTheCaller` (matrix row) | `Delete_ReturnsForbidden_AndTheTaskSurvives_WhenTheUserLacksPermission` |

## Authentication (slide 26: missing / invalid / valid)

| Scenario | Test |
|----------|------|
| Token missing | `GetTasks_ReturnsUnauthorized_WhenThereIsNoToken` |
| Token garbage | `GetTasks_ReturnsUnauthorized_WhenTheTokenIsGarbage` |
| Token expired | `GetTasks_ReturnsUnauthorized_WhenTheTokenHasExpired` |
| Wrong signing key | `GetTasks_ReturnsUnauthorized_WhenTheTokenIsSignedWithAnotherKey` |
| Wrong audience | `GetTasks_ReturnsUnauthorized_WhenTheTokenIsForAnotherAudience` |
| Tampered signature | `GetTasks_ReturnsUnauthorized_WhenTheSignatureWasTampered` |
| Not a Bearer scheme | `GetTasks_ReturnsUnauthorized_WhenTheSchemeIsNotBearer` |
| Token valid | `GetTasks_ReturnsOk_WhenTheTokenIsValid` |
| Control experiment (hand-built token, nothing broken) | `CustomToken_IsAcceptedWhenNothingIsBroken_SoTheNegativeTestsAboveProveSomething` |
| Login success / wrong password / unknown user / missing fields | `Login_ReturnsAToken_ThatWorksOnAProtectedEndpoint`, `Login_ReturnsUnauthorized_WhenThePasswordIsWrong`, `Login_ReturnsTheSameStatus_WhenTheUserDoesNotExist`, `Login_ReturnsBadRequest_WhenFieldsAreMissing` |
| Too many logins | `Login_ReturnsTooManyRequests_WithRetryAfter_WhenTheLimitIsExceeded` |

## Other users and security behaviour

| Area | Test |
|------|------|
| `POST /api/users`, transfer-tasks: 401 / 403 / 404 | `Endpoint_ReturnsTheExpectedStatus_ForTheCaller` (matrix rows) |
| Username validation | `CreateUser_RejectsAUsernameWithSpacesAndSymbols` |
| CORS allowed / blocked / no credentials / unused method | `Preflight_AllowsTheConfiguredOrigin_WithoutAToken`, `Preflight_DoesNotAllowAnUnapprovedOrigin`, `Cors_DoesNotAllowCredentials`, `Preflight_DoesNotAllowAMethodTheApiDoesNotUse` |
| Security headers, no caching | `Responses_CarryTheSecurityHeaders_EvenWhenTheRequestIsRejected`, `ApiResponses_AreNotCached` |
| Malformed JSON gives 400 | `MalformedJson_ReturnsBadRequest_NotAServerError` |
| Health check is public | `HealthCheck_IsPublic_AndReportsTheDatabase` |
| Permissions on `/api/auth/me` | `Me_ListsThePermissionsOfTheRole` |

## Known gaps (homework material)

* **GAP:** `POST /api/tasks` without a token is not a matrix row yet. Add `new object?[] { "POST", "/api/tasks", null, HttpStatusCode.Unauthorized }`.
* "Server error" for `GET /api/tasks` (slide 26: *success / server error*): needs a way to make the database fail, for example a factory with a broken connection string, then assert a 500 with a `traceId` and **no** exception text.
* The 100 KB body limit is a Kestrel setting; the in-memory test server cannot test it.
* Tests for `UserService` (transfer + rollback) and `AuthService` as unit tests with Moq.
