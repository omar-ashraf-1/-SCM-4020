# SCM-4020 — Training Enrolment / Seat Capacity

Individual Software Configuration Management assignment (Lectures 4–6).

## Assignment configuration

- Assignment number: `4020` (student ID ends in `9`; the project selection uses the student-ID digit, not the assignment number).
- Project: Training — Enrolment / Seat Capacity.
- Namespace: `scm-4020`.
- Service A owns enrolment transactions and exposes REST, SOAP 1.1 and WebSocket.
- Service B owns seat capacity and exposes gRPC.
- Resources: `4020-R1` = 4040 seats, `4020-R2` = 4045 seats, `4020-R3` = 4050 seats.
- Business rules: one active enrolment per team per course; 1–5 seats per enrolment.
- Full machine-readable values: `assignment-config.json`.

## Prerequisites

.NET 10 SDK, Docker, kubectl, and (for local Kubernetes) kind. Run commands from repository root.

## Run locally

Terminal 1:

```bash
dotnet run --project ServiceB/ServiceB.csproj
```

Terminal 2 (set a private development signing key first):

```bash
# PowerShell: $env:JWT_SIGNING_KEY = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
# Bash: export JWT_SIGNING_KEY="$(python3 -c 'import secrets; print(secrets.token_urlsafe(48))')"
dotnet run --project ServiceA/ServiceA.csproj
```

Service A uses `http://localhost:5066` or the URL printed by `dotnet run`. Service B gRPC listens on `localhost:5292` (HTTP/2). If the Service A URL differs, set `BASE_URL` accordingly.

## Local demo accounts and JWT

For the isolated assignment demo only, `/auth/token` issues a 30-minute token for either `student` or `admin`; password for both dummy accounts is `SCM4020-local-only`. The endpoint is intentionally a local demonstration helper, not production authentication. Alternatively create signed tokens offline:

```bash
export JWT_SIGNING_KEY='the-same-random-secret-used-by-Service-A-at-runtime'
python3 scripts/generate-token.py --user student
python3 scripts/generate-token.py --user admin
```

REST endpoints require a valid signed token. GET and POST accept `User` or `Admin`; PUT and DELETE require `Admin`. The WebSocket handshake uses `?access_token=...` because browser WebSocket clients cannot set an Authorization header.

## REST examples

```bash
curl -X POST "$BASE_URL/api/transactions" \\
  -H "Authorization: Bearer $USER_TOKEN" -H 'Content-Type: application/json' \\
  -d '{"teamId":"TEAM-1","courseId":"CS101","resourceId":"4020-R1","seats":3}'
curl "$BASE_URL/api/resources/4020-R1/availability" -H "Authorization: Bearer $USER_TOKEN"
curl "$BASE_URL/api/transactions" -H "Authorization: Bearer $USER_TOKEN"
```

OpenAPI JSON is available at `/openapi/v1.json` in Development. SOAP endpoint is `/Soap/Availability`; WSDL metadata is exposed by CoreWCF HTTP metadata. SOAP and gRPC are intended for internal/local testing; use port-forwarding when deployed.

## WebSocket console client

```bash
dotnet run --project tests/WsConsoleClient -- ws://localhost:5066/ws "$USER_TOKEN" 4020-R1
```

Keep the console connection open, then create/update/cancel a transaction for the subscribed resource. Events contain `transactionId`, `resourceId`, `eventType`, and `remainingCapacity`.

## Tests

```bash
export BASE_URL=http://localhost:5066
export USER_TOKEN='...'
export ADMIN_TOKEN='...'
bash tests/api-smoke-test.sh
```

The script checks missing/invalid JWT, creation, the 1–5 seat boundary, insufficient capacity, duplicate enrolment rejection, administrator-only update/delete, and duplicate cancellation. Also stop Service B temporarily and confirm a new REST creation returns 502 without creating a transaction; restart Service B and verify state. Verify the SOAP request in `soap-request.xml`, the invalid-resource SOAP fault in `docs/soap-request-invalid.xml`, gRPC availability, and WebSocket events as part of the individual demonstration. Failed capacity changes are rejected by Service B without changing its state.

## Reset initial state

Obtain an admin token, then:

```bash
curl -X POST "$BASE_URL/admin/reset" -H "Authorization: Bearer $ADMIN_TOKEN"
```

This restores the initial capacities and clears in-memory transactions. Data is intentionally in-memory and resets when services restart.

## Docker

From repository root:

```bash
docker build -f ServiceB/Dockerfile -t scm-4020-service-b:1.0 .
docker build -f ServiceA/Dockerfile -t scm-4020-service-a:1.0 .
docker network create scm4020-net || true
docker run -d --name scm4020-b --network scm4020-net -p 5292:5292 scm-4020-service-b:1.0
docker run -d --name scm4020-a --network scm4020-net -p 8080:8080 -e Grpc__ServiceBAddress=http://scm4020-b:5292 -e JWT_SIGNING_KEY="$JWT_SIGNING_KEY" scm-4020-service-a:1.0
```

## Kubernetes (kind)

```bash
kind create cluster --name scm4020
kind load docker-image scm-4020-service-a:1.0 --name scm4020
kind load docker-image scm-4020-service-b:1.0 --name scm4020
kubectl apply -f k8s/namespace.yaml
kubectl create secret generic scm-4020-secrets -n scm-4020 --from-literal=jwt-signing-key="$JWT_SIGNING_KEY"
kubectl apply -n scm-4020 -f k8s/
kubectl rollout status deployment/service-b -n scm-4020
kubectl rollout status deployment/service-a -n scm-4020
kubectl port-forward -n scm-4020 service/service-a 8080:8080
```

Demonstrate replacement/rolling update with `kubectl rollout restart deployment/service-a -n scm-4020` and capture `kubectl get pods -n scm-4020 -w` output. Do not commit a real Secret manifest or signing key.

## CI/CD

`Jenkinsfile` checks out the repository, builds both services and the WebSocket console client, runs configuration checks, builds version-tagged images, loads them into kind and deploys the manifests. Configure Jenkins agent with .NET 10, Docker, kind and kubectl, create a Jenkins Secret Text credential named `SCM4020_JWT_SIGNING_KEY`, and create the kind cluster `scm4020` before running the pipeline. A local equivalent can run the same commands manually. Store command output/screenshots under `logs/` before submission.

## Important limitations / verification

- This assignment uses in-memory storage and one replica per service, as permitted by the brief.
- Dummy local credentials and HTTP/h2c are for isolated local development only. Never expose them publicly.
- Run the build and smoke tests on the target machine and capture real output. This environment did not have the .NET SDK, Docker or Kubernetes tools installed, so no successful build/deployment is claimed here.
- No external code is intentionally copied; package dependencies and their versions are declared in the project files.
