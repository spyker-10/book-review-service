# Book review service

A small backend service to search books and to write, read, update and delete reviews about them.
Book data comes from the public [Open Library](https://openlibrary.org/developers/api) API. A review is accepted
immediately and completed in the background with the data of its book (title, authors, cover, ...).

- [Run it](#run-it)
- [Try it](#try-it)
- [API](#api)
- [How it works](#how-it-works)
- [Design choices](#design-choices)
- [Configuration](#configuration)
- [Tests and code quality](#tests-and-code-quality)
- [Known limits and next steps](#known-limits-and-next-steps)
- [Troubleshooting](#troubleshooting)

## Run it

The only requirement is [Docker](https://docs.docker.com/get-docker/) (with Docker Compose).

```bash
docker compose up -d --build --wait
```

Then open **http://localhost:8080**: it shows the Swagger page, where every endpoint can be tried
from the browser.

Two scripts do the same and also open the browser when the service is ready:

| System        | Command     |
|---------------|-------------|
| Windows       | `.\run.ps1` |
| macOS / Linux | `./run.sh`  |

To stop:

```bash
docker compose down        # keeps the data
docker compose down -v     # also deletes the database
```

What gets started:

| Container  | What it is                                  | Reachable at                                      |
|------------|---------------------------------------------|---------------------------------------------------|
| `api`      | The HTTP API                                | http://localhost:8080                             |
| `worker`   | Background process that completes reviews   | -                                                 |
| `db`       | MariaDB, where reviews are stored           | `localhost:3306` (`user` / `password`)            |
| `rabbitmq` | Queue between the API and the worker        | http://localhost:15672 (`user` / `password`)      |
| `redis`    | Cache of the book data (on by default)      | -                                                 |

## Try it

The same steps can be done from the Swagger page. With `curl`:

```bash
# 1. Search a book and take the "id" of one of the results
curl "http://localhost:8080/book/search?q=dracula"

# 2. Write a review for that book: the answer is 202 and contains the id of the review
curl -i -X POST "http://localhost:8080/review" \
  -H "Content-Type: application/json" \
  -d '{"id": "OL85892W", "review": "A classic that still works.", "score": 9}'

# 3. Read the review: 202 while it is being processed, 200 with the book data when ready
curl -i "http://localhost:8080/review/<review id>"

# 4. Change text and score
curl -i -X PUT "http://localhost:8080/review/<review id>" \
  -H "Content-Type: application/json" \
  -d '{"review": "Even better the second time.", "score": 10}'

# 5. Delete it
curl -i -X DELETE "http://localhost:8080/review/<review id>"
```

A completed review looks like this:

```json
{
  "id": "01a25aa0-e017-706f-90f2-98435a0f37d8",
  "bookId": "OL85892W",
  "review": "A classic that still works.",
  "score": 9,
  "status": "completed",
  "book": {
    "title": "Dracula",
    "authors": ["Bram Stoker"],
    "languages": ["rus", "ger", "tur", "gle", "fre", "spa", "glg", "dut", "hun", "por", "cat", "pol", "eng", "alb", "chi", "ita"],
    "subjects": ["English literature", "Fiction", "Horror", "Horror stories", "Horror tales", "Monsters", "Thriller", "Vampires", "Vampires in literature", "Horror fiction"],
    "coverUrl": "https://covers.openlibrary.org/b/id/12216503-M.jpg"
  },
  "createdAt": "2026-12-09T11:47:02.295237+00:00",
  "updatedAt": "2026-12-09T11:47:02.315794+00:00"
}
```

## API

| Method and path                         | What it does                              | Answers                                   |
|-----------------------------------------|-------------------------------------------|-------------------------------------------|
| `GET /book/search?q={keywords}&page={n}` | Searches books by title and author       | `200`, `400`, `429`, `503`                |
| `POST /review`                          | Accepts a new review                      | `202`, `400`, `422`, `429`, `503`         |
| `GET /review/{id}`                      | Reads a review and its status             | `202` processing, `200` ready, `404`      |
| `PUT /review/{id}`                      | Changes text and score                    | `200`, `400`, `404`                       |
| `DELETE /review/{id}`                   | Deletes a review                          | `204`, `404`                              |
| `GET /health`                           | Tells whether the API is up               | `200`                                     |

The full description, with the shape of every request and answer, is in the Swagger page
(`/swagger`) and in the OpenAPI document (`/openapi/v1.json`).

**Search.** `page` is optional and starts from 1; without it the first page is returned. A page
has up to 32 books. The answer says how many books match in total and
whether another page follows:

```json
{ "count": 2599, "page": 1, "hasNextPage": true, "results": [ { "id": "OL85892W", "title": "Dracula", "authors": ["Bram Stoker"], "languages": ["eng", "ita"], "subjects": ["Horror"], "coverUrl": "..." } ] }
```

Open Library looks for the words in titles, author names and the other details of a book. Of the
subjects of a book, which can be hundreds, the first 10 are kept.

**Validation of a review.**

| Field    | Rule                                                                                       |
|----------|--------------------------------------------------------------------------------------------|
| `id`     | Required, the id of a book on Open Library as given by the search, for example `OL85892W`. |
| `review` | Required, at most 2000 characters, no control characters (new lines and tabs are allowed). |
| `score`  | Required, a whole number from 1 to 10.                                                     |

**Errors.** Every error has the same shape, [Problem Details](https://www.rfc-editor.org/rfc/rfc9457)
(`application/problem+json`):

| Code  | When                                                                          |
|-------|-------------------------------------------------------------------------------|
| `400` | A field is missing or not valid; the answer names the field.                  |
| `404` | No review has that id.                                                        |
| `422` | The request is well formed, but no book has that `id` on Open Library.        |
| `429` | Too many searches or new reviews in a minute; `Retry-After` says when to retry. |
| `503` | Open Library is down or too slow; the request can be sent again later.        |
| `500` | Unexpected error; no internal detail is sent to the client.                   |

**Status of a review.**

| Status      | Meaning                                                              | `GET /review/{id}` |
|-------------|----------------------------------------------------------------------|--------------------|
| `pending`   | Accepted, the book data is not there yet.                            | `202`              |
| `completed` | Ready, with the book data.                                           | `200`              |
| `failed`    | The book data could not be read, after several attempts.             | `200`              |

## How it works

### The parts

```mermaid
flowchart TB
    client([Client])

    subgraph compose[Docker Compose]
        api[API]
        worker[Worker]
        queue[[RabbitMQ<br/>queue of review ids]]
        db[(MariaDB<br/>reviews)]
        redis[(Redis<br/>cache of book data)]
    end

    openlibrary[(Open Library<br/>public book API)]

    client -->|HTTP| api
    api -->|publish| queue
    queue -->|deliver| worker
    api -->|read / write| db
    worker -->|write| db
    api -->|book data| redis
    worker -->|book data| redis
    redis -.->|on cache miss| openlibrary
```

The API and the worker look for book data in the cache first. When it is not there, they ask
Open Library and store the answer in the cache (the dotted arrow).

### The life of a review

```mermaid
sequenceDiagram
    participant Client
    participant API
    participant Cache as Redis cache
    participant OpenLibrary as Open Library
    participant DB as MariaDB
    participant Queue as RabbitMQ
    participant Worker

    Client->>API: POST /review
    API->>Cache: 1. does the book exist?
    opt not in cache
        API->>OpenLibrary: read the book
        API->>Cache: store the book
    end
    API->>DB: 2. save review (pending)
    API->>Queue: 3. publish review id
    API-->>Client: 202 Accepted + review id

    Note over Queue,Worker: later, in a separate process

    Queue->>Worker: 4. review id
    Worker->>Cache: 5. read the book
    Note over Worker,Cache: normally found: the API stored it at step 1
    Worker->>DB: 6. save book data (completed)

    Client->>API: GET /review/{id}
    API->>DB: read review
    API-->>Client: 200 OK + review with book data
```

1. `POST /review` checks that the book exists: in the cache first, on Open Library when it is not
   there.
2. The review is saved in the database with status `pending`.
3. A message with the id of the review goes to the queue, and the client gets `202` with the
   review and its id.
4. The worker, a separate process, receives the message.
5. It reads the book, normally from the cache, where the API stored it at step 1.
6. It saves the book data in the database and sets the status to `completed`.

From then on `GET /review/{id}` answers `200` with the complete data.

### Code layout

```
src/
  BookReviews.Api             HTTP API: controllers, request and response objects, error handling
  BookReviews.Worker          background process: reads the queue and completes the reviews
  BookReviews.Core            the rules of the service; depends on nothing else
  BookReviews.Infrastructure  the outside world: database, Open Library, RabbitMQ, Redis
tests/
  BookReviews.UnitTests         fast tests, no containers
  BookReviews.IntegrationTests  the API in memory, plus real MariaDB, RabbitMQ and Redis
db/schema.sql                 the table, created when the database container starts
```

`Core` defines what the service needs as interfaces (`IBookCatalog`, `IReviewRepository`,
`IReviewQueue`) and `Infrastructure` implements them (`OpenLibraryClient`, `ReviewRepository`,
`RabbitMqReviewQueue`). The API and the worker only know the interfaces. This is what lets the
tests replace Open Library, the database and the queue with fakes, and it means that changing the
book API, the database or the broker touches one class.

## Design choices

**C# and .NET 10, with MVC controllers.** A mainstream, typed stack with dependency injection,
validation, OpenAPI and background services built in. Controllers were preferred to Minimal APIs
because routing, validation attributes and documented answers sit together in one familiar place.

**Open Library as the book API.** It is the first API suggested by the assignment. A search
answers in one or two seconds and a book that does not exist is reported at once. The service was
first written on Gutendex, which often needed 15 to 60 seconds for a search and at times did not
answer at all. Moving to Open Library replaced one class (`OpenLibraryClient` in place of the
Gutendex one) and its tests; controllers, services, worker and cache were not touched, because
they only know the `IBookCatalog` interface.

**MariaDB with Dapper.** The database is the one provided with the assignment. With one table and
five queries, Dapper keeps the SQL visible and under control; an ORM would add more than it gives.

**One service, two processes.** The API and the worker are two executables and two containers, but
one code base and one database. They are split because they have different jobs and scale
differently: more API containers for more requests, more worker containers for more reviews to
complete. They are not two microservices because they are one piece of business, owned by one
team, on the same data: separate repositories, databases and deployments would add cost without a
benefit at this size. If the service grew, the worker is the natural candidate to become its own
service, and the queue is already the only thing connecting the two.

**A queue between API and worker.** The slow and unreliable part, reading the book from an
external API, is taken out of the request. The client gets an answer at once, and a slow or
unavailable Open Library delays the completion of a review instead of failing the request. Messages
and queue are persistent, and a message leaves the queue only when the worker confirms it has
finished: if the worker stops halfway, RabbitMQ delivers the message again.

**Processing a review twice is harmless.** RabbitMQ can deliver the same message more than once.
The worker ignores reviews that are no longer `pending`, and the database updates are written as
`... WHERE id = @id AND status = 'Pending'`: only the first one changes the review.

**A review is not lost when the queue is down.** Saving to the database and publishing to the
broker are two writes on two different systems, and nothing can make them succeed or fail together
(the "dual write" problem). The service saves to the database first, because the database is the
source of truth and a message can always be rebuilt from it. If publishing then fails, the review
stays `pending` and the client still gets `202`. The worker checks the database every 30 seconds
for reviews left `pending` for more than a minute and completes them without the queue. The
natural evolution is the **transactional outbox** pattern: the message is written to an `outbox`
table in the same transaction as the review, and a separate process publishes it to the broker.
It is the general solution when there are several kinds of message or several services listening;
here the `pending` status already tells what is left to do, so the simpler check is enough.

**Retries.** In the worker, when Open Library is unavailable the book is asked up to 3 times, waiting
5 and then 10 seconds; after that the review becomes `failed`. Errors that are not about Open Library
(for example the database is down) put the message back in the queue. If RabbitMQ cannot be
reached, the worker keeps trying to connect instead of stopping.

**Timeouts on the book API.** An external API can be slow or down, so every call has a limit:

- A call to Open Library waits 10 seconds for each attempt and 30 seconds in total, with a retry
  after a failure. These are the standard settings of the .NET resilience library.
- The book check in `POST /review` waits 10 seconds at most, then answers `503`: the client can
  send the review again later.
- When Open Library keeps failing, the calls are paused for a few seconds instead of piling up
  (circuit breaker).

**Redis cache, on by default.** A search is stored for 10 minutes and every book for 24 hours. A
search also stores each of its books, so the review that usually follows a search finds the book
already there, both in the API and in the worker. A search takes one or two seconds the first
time and about 10 milliseconds the second. The cache is an optimisation only: it can be turned off
with one setting, and if Redis is down the service calls Open Library directly.

**Rate limiting on the two endpoints that call Open Library.** `GET /book/search` and `POST /review`
are the expensive ones: they call a free API that belongs to someone else, a search can stay open
for up to 30 seconds, and a new review writes to the database and to the queue. Each client (IP
address) may send 30 searches and 20 new reviews per minute; past that the answer is `429` with a
`Retry-After` header, and the request never reaches Open Library. Reading, updating and deleting a
review are single fast queries on our own database and are not limited. It uses the rate limiter
built into ASP.NET Core, with a fixed one-minute window, and the limits are settings.

**Deleting really deletes.** `DELETE` removes the row. There is no requirement to restore reviews
or keep their history, and a person deleting their own text expects it to be gone. A "soft"
delete would only change the repository and the schema.

## Configuration

Settings are read from environment variables (set in `docker-compose.yaml`) or from
`appsettings.json`.

| Setting                            | Default                 | Meaning                                                    |
|------------------------------------|-------------------------|------------------------------------------------------------|
| `BookCache__Enabled`               | `true` in compose       | `false` calls Open Library directly, without Redis.        |
| `BookCache__BookTtlHours`          | `24`                    | How long a book stays in the cache.                        |
| `BookCache__SearchTtlMinutes`      | `10`                    | How long a search stays in the cache.                      |
| `OpenLibrary__BaseUrl`             | `https://openlibrary.org/` | Address of the book API.                                |
| `Reviews__BookCheckTimeoutSeconds` | `10`                    | Longest wait for the book check in `POST /review`.         |
| `RateLimiting__SearchPerMinute`    | `30`                    | Searches allowed per minute for each IP address.           |
| `RateLimiting__ReviewsPerMinute`   | `20`                    | New reviews allowed per minute for each IP address.        |
| `ConnectionStrings__Database`      | set in compose          | MariaDB connection string.                                 |
| `ConnectionStrings__Redis`         | set in compose          | Redis address; required only when the cache is on.         |
| `RabbitMq__Host` / `Username` / `Password` | set in compose  | RabbitMQ connection.                                       |
| `DB_PORT`                          | `3306`                  | Port of the database on the host (see Troubleshooting).    |

## Tests and code quality

Running the tests needs the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Docker
running (some tests start real containers).

```bash
dotnet test
```

50 tests, in about half a minute:

- **Unit tests (25)**: validation rules, the review service, the worker logic (missing book,
  duplicate messages, catalog unavailable), the Open Library client against canned answers, the
  cache.
- **Integration tests (25)**:
  - the real API running in memory, called over HTTP, with Open Library, database and queue
    replaced by fakes: every endpoint with its main answers, and the rate limit;
  - the repository against a real MariaDB with the real `db/schema.sql`;
  - the queue against a real RabbitMQ;
  - the cache against a real Redis;
  - the two background services of the worker.

The containers are the same images used by `docker-compose.yaml`, started by
[Testcontainers](https://dotnet.testcontainers.org/).

Code quality is enforced at every build (`Directory.Build.props`, `.editorconfig`):

- nullable reference types on;
- .NET code analysis at the recommended level and code style checks;
- every warning is an error, so nothing gets ignored.

## Known limits and next steps

- **No users.** There is no authentication: anyone can change or delete any review.
- **Reviews are not listed.** There is no endpoint to list reviews, for example by book; the
  assignment did not ask for it.
- **A `failed` review stays failed.** It can be deleted and sent again; there is no retry
  endpoint.
- **Ids belong to Open Library.** A review stores the id of the book as Open Library gives it;
  using another book API would need a way to tell which catalog an id comes from.
- **One message at a time per worker.** To complete more reviews in parallel, start more workers
  (`docker compose up -d --scale worker=3`).
- **Rate limits are counted per API container.** With several API containers each one counts on
  its own; a shared limit needs a shared counter, for example on Redis. Behind a proxy or a load
  balancer the client address must be read from the forwarded headers.
- **Outbox pattern** as the evolution of the periodic check, as explained above.
- **Pipeline.** A CI pipeline running build and tests at every push is the next thing to add.

## Troubleshooting

**A port is already in use.** The stack uses ports 8080 (API), 3306 (database), 5672 and 15672
(RabbitMQ) on the host. If 3306 is taken by a local MySQL or MariaDB, choose another one:

```bash
DB_PORT=3307 docker compose up -d --build --wait      # macOS / Linux
```

```powershell
$env:DB_PORT = 3307; docker compose up -d --build --wait      # Windows
```

**A search or a new review answers `503`.** Open Library is slow or down at that moment. Try
again after a few seconds.

**Start from scratch.** `docker compose down -v` deletes the database, then start again.

**Logs.** `docker compose logs api` and `docker compose logs worker`.
