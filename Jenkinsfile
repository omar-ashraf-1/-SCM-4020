pipeline {
  agent any
  environment {
    IMAGE_A = 'scm-4020-service-a:1.0'
    IMAGE_B = 'scm-4020-service-b:1.0'
  }
  stages {
    stage('Checkout') { steps { checkout scm } }
    stage('Build and test') {
      steps {
        sh 'dotnet build ServiceA/ServiceA.csproj -c Release'
        sh 'dotnet build ServiceB/ServiceB.csproj -c Release'
        sh 'dotnet build tests/WsConsoleClient/WsConsoleClient.csproj -c Release'
        sh 'bash tests/verify-config.sh'
      }
    }
    stage('Build images') {
      steps {
        sh 'docker build -f ServiceA/Dockerfile -t $IMAGE_A .'
        sh 'docker build -f ServiceB/Dockerfile -t $IMAGE_B .'
      }
    }
    stage('Deploy') {
      steps {
        sh 'kind load docker-image $IMAGE_A --name scm4020'
        sh 'kind load docker-image $IMAGE_B --name scm4020'
        sh 'kubectl apply -f k8s/namespace.yaml'
        withCredentials([string(credentialsId: 'SCM4020_JWT_SIGNING_KEY', variable: 'JWT_SIGNING_KEY')]) {
          sh 'kubectl create secret generic scm-4020-secrets -n scm-4020 --from-literal=jwt-signing-key="$JWT_SIGNING_KEY" --dry-run=client -o yaml | kubectl apply -f -'
        }
        sh 'kubectl apply -n scm-4020 -f k8s/'
        sh 'kubectl rollout status deployment/service-b -n scm-4020'
        sh 'kubectl rollout status deployment/service-a -n scm-4020'
      }
    }
  }
  post { always { archiveArtifacts artifacts: 'logs/**/*', allowEmptyArchive: true } }
}
