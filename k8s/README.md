# Despliegue en Kubernetes

Los archivos de esta carpeta son los manifiestos estaticos usados para explicar `ConfigMap`, `Secret`, `Deployment` y `Service`.

Para despliegues parametrizables por entorno se recomienda el chart de [`helm/bootcamp-api`](../helm/bootcamp-api/README.md), que evita duplicar manifiestos y permite ejecutar `helm upgrade --install` con distintos archivos de valores.

## Manifiestos estaticos

```bash
kubectl apply -f k8s/configmap.yaml
kubectl apply -f k8s/secret.yaml
kubectl apply -f k8s/deployment.yaml
kubectl apply -f k8s/service.yaml
```

El `secret.yaml` contiene unicamente un valor didactico. Base64 codifica, pero no cifra; no se deben versionar credenciales reales.

