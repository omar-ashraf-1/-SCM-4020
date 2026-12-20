#!/usr/bin/env bash
set -euo pipefail
BASE_URL="${BASE_URL:-http://localhost:5066}"
: "${USER_TOKEN:?Set USER_TOKEN to a student JWT}"
: "${ADMIN_TOKEN:?Set ADMIN_TOKEN to an admin JWT}"
fail() { echo "FAIL: $*" >&2; exit 1; }
status() { curl -sS -o /tmp/scm-response.json -w '%{http_code}' "$@"; }

code=$(status "$BASE_URL/api/transactions" )
[[ "$code" == 401 ]] || fail "missing JWT should return 401 (got $code)"
code=$(curl -sS -o /dev/null -w '%{http_code}' -H 'Authorization: Bearer invalid.token.value' "$BASE_URL/api/transactions")
[[ "$code" == 401 ]] || fail "invalid JWT should return 401 (got $code)"

body='{"teamId":"TEAM-DEMO-1","courseId":"COURSE-DEMO-1","resourceId":"4020-R1","seats":5}'
code=$(status -X POST "$BASE_URL/api/transactions" -H "Authorization: Bearer $USER_TOKEN" -H 'Content-Type: application/json' -d "$body")
[[ "$code" == 201 ]] || fail "create transaction expected 201 (got $code): $(cat /tmp/scm-response.json)"
ID=$(python3 -c 'import json; print(json.load(open("/tmp/scm-response.json"))["id"])')

code=$(status "$BASE_URL/api/transactions/$ID" -H "Authorization: Bearer $USER_TOKEN")
[[ "$code" == 200 ]] || fail "GET by ID expected 200 (got $code)"

code=$(status -X POST "$BASE_URL/api/transactions" -H "Authorization: Bearer $USER_TOKEN" -H 'Content-Type: application/json' -d '{"teamId":"TEAM-BOUNDARY","courseId":"CS101","resourceId":"4020-R1","seats":6}')
[[ "$code" == 400 ]] || fail "more than 5 seats expected 400 (got $code)"
code=$(status -X POST "$BASE_URL/api/transactions" -H "Authorization: Bearer $USER_TOKEN" -H 'Content-Type: application/json' -d '{"teamId":"TEAM-CAPACITY","courseId":"CS101","resourceId":"4020-R1","seats":5000}')
[[ "$code" == 400 ]] || fail "insufficient capacity expected 400 (got $code)"

code=$(status -X POST "$BASE_URL/api/transactions" -H "Authorization: Bearer $USER_TOKEN" -H 'Content-Type: application/json' -d "$body")
[[ "$code" == 409 ]] || fail "duplicate team/course expected 409 (got $code)"

code=$(status -X PUT "$BASE_URL/api/transactions/$ID" -H "Authorization: Bearer $USER_TOKEN" -H 'Content-Type: application/json' -d '{"resourceId":"4020-R1","seats":4}')
[[ "$code" == 403 ]] || fail "non-admin PUT expected 403 (got $code)"
code=$(status -X PUT "$BASE_URL/api/transactions/$ID" -H "Authorization: Bearer $ADMIN_TOKEN" -H 'Content-Type: application/json' -d '{"resourceId":"4020-R1","seats":4}')
[[ "$code" == 200 ]] || fail "admin PUT expected 200 (got $code)"

code=$(status -X DELETE "$BASE_URL/api/transactions/$ID" -H "Authorization: Bearer $ADMIN_TOKEN")
[[ "$code" == 204 ]] || fail "admin DELETE expected 204 (got $code)"
code=$(status -X DELETE "$BASE_URL/api/transactions/$ID" -H "Authorization: Bearer $ADMIN_TOKEN")
[[ "$code" == 409 ]] || fail "duplicate cancellation expected 409 (got $code)"

echo "PASS: JWT missing/invalid, REST create, business-rule duplicate, role restriction, update, cancel, duplicate release prevention."
