#!/usr/bin/env bash
set -euo pipefail
python3 -m json.tool assignment-config.json >/dev/null
python3 -m json.tool ServiceA/appsettings.json >/dev/null
python3 - <<'PY'
import json
c=json.load(open('assignment-config.json'))
assert c['assignmentNumber']==4020
assert c['studentIdLastDigit']==9
assert c['namespace']=='scm-4020'
assert [r['initialCapacity'] for r in c['resources']]==[4040,4045,4050]
assert c['businessRules']['oneActiveEnrolmentPerTeamPerCourse'] is True
assert c['businessRules']['maximumSeatsPerEnrolment']==5
PY
grep -q 'rpc GetAvailability' ServiceB/Protos/capacity.proto
grep -q 'rpc ReserveSeats' ServiceB/Protos/capacity.proto
grep -q 'rpc ReleaseSeats' ServiceB/Protos/capacity.proto
grep -q 'rpc ResetCapacity' ServiceB/Protos/capacity.proto
grep -q 'MapGet("/ws"' ServiceA/Program.cs
grep -q 'JwtBearerDefaults' ServiceA/Program.cs
grep -q 'RequireRole("Admin")' ServiceA/Program.cs
test -f ServiceA/Dockerfile && test -f ServiceB/Dockerfile
test -f Jenkinsfile && test -f k8s/service-a.yaml && test -f k8s/service-b.yaml
echo 'PASS: assignment configuration and required project artifacts are present.'
