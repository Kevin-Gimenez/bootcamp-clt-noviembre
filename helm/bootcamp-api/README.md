# Chart `bootcamp-api`

El chart despliega la API, su `ConfigMap`, `Deployment` y `Service`. Por seguridad, espera que el Secret `bootcamp-api-secret` ya exista en el namespace.

```powershell
kubectl create namespace bootcamp --dry-run=client -o yaml | kubectl apply -f -

kubectl create secret generic bootcamp-api-secret `
  --namespace bootcamp `
  --from-literal="ConnectionStrings__BootcampDb=Host=host.minikube.internal;Port=5432;Database=bootcamp_db;Username=bootcamp_user;Password=<password>" `
  --dry-run=client -o yaml | kubectl apply -f -
```

Despliegue manual equivalente al que realiza el pipeline:

```powershell
helm upgrade --install bootcamp-api .\helm\bootcamp-api `
  --namespace bootcamp `
  --rollback-on-failure `
  --timeout 5m `
  --set-string image.tag=1.0 `
  --set image.pullPolicy=Always `
  --set-string configMap.minimumStock=5
```

Para verificar el release:

```powershell
helm status bootcamp-api --namespace bootcamp
kubectl get pods,service --namespace bootcamp
kubectl rollout status deployment/bootcamp-api --namespace bootcamp
```

El Service es `ClusterIP`. Desde la PC se puede acceder temporalmente con:

```powershell
kubectl port-forward --namespace bootcamp service/bootcamp-api 9090:80
```

