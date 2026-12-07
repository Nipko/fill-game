// Límites por ruta del servidor propio: los mismos que la etapa de API Gateway (lib/config.ts, apiThrottle y
// deleteThrottle). Un test los compara con loadConfig para que no se separen.
export const SERVER_THROTTLE = {
  default: { rateLimit: 50, burstLimit: 100 },
  delete: { rateLimit: 2, burstLimit: 5 },
} as const;
