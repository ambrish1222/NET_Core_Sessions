# Practical assessment kit (Session 20, slides 9-13 and 19)

For the trainer, and for a student who wants to rehearse.

| File | Purpose |
|------|---------|
| `tasks.md` | The four practical tasks: requirements, acceptance checks, where the reference solution lives |
| `task4-cors/run-broken.sh` | Starts the API with a CORS mistake (Task 4) |
| `task4-cors/verify.sh` | Proves the fix the way a browser would (preflight) |
| `rubric.md` | What the trainer checks in the code review, and what 100 / 70 / 40 mean per criterion |
| `scoring-template.json` | One JSON per student; `python3 scripts/score.py assessment/scoring-template.json` gives the total |
| `../docs/interview-qa.md` | The 32 technical questions with model answers |

## Suggested running order (about 45 minutes per student)

| Min | Part |
|-----|------|
| 10 | Final demo (`docs/final-demo.md`, the 12 steps and the "explain the why" rule) |
| 10 | Code review: the trainer opens the files named in `rubric.md` |
| 15 | Practical tasks 1-4 (`tasks.md`): the student chooses the order; Task 4 is the shortest if the trainer started `run-broken.sh` first |
| 10 | Technical questions: 2 per area (C#, ASP.NET Core, EF Core/SQL, security/testing), taken from `docs/interview-qa.md` |

Scoring: fill `scoring-template.json` (marks 0-100 per criterion), run `scripts/score.py`. The weights (20/20/15/15/10/10/10) and the
bands are the **suggested** ones of slide 19; edit `scripts/score.py` to change them.

## For the student

Do not memorise the answers: `docs/interview-qa.md` ties each one to a file in this project, which is where the trainer will
ask you to point. Run `python3 scripts/final-check.py --run --live http://localhost:5080` before you walk in.
