#!/usr/bin/env bash
# Run from repository root after creating the kind cluster and SCM-4020 secret.
set -euo pipefail
NAMESPACE=scm-4020
IMAGE_A=scm-4020-service-a:1.0
IMAGE_B=scm-4020-service-b:1.0
CLUSTER_NAME="${KIND_CLUSTER_NAME:-scm4020}"

echo '[1/5] Verify assignment configuration and required artifacts'
bash tests/verify-config.sh
echo '[2/5] Build both services and WebSocket console client'
dotnet build ServiceA/ServiceA.csproj -c Release
dotnet build ServiceB/ServiceB.csproj -c Release
dotnet build tests/WsConsoleClient/WsConsoleClient.csproj -c Release
echo '[3/5] Build version-tagged images'
docker build -f ServiceB/Dockerfile -t "$IMAGE_B" .
docker build -f ServiceA/Dockerfile -t "$IMAGE_A" .
echo '[4/5] Load images and apply Kubernetes resources'
kind load docker-image "$IMAGE_B" --name "$CLUSTER_NAME"
kind load docker-image "$IMAGE_A" --name "$CLUSTER_NAME"
kubectl apply -f k8s/namespace.yaml
kubectl apply -n "$NAMESPACE" -f k8s/
echo '[5/5] Wait for rollout'
kubectl rollout status deployment/service-b -n "$NAMESPACE"
kubectl rollout status deployment/service-a -n "$NAMESPACE"
echo 'PASS: build, verification, image build/load and Kubernetes deployment completed.'
