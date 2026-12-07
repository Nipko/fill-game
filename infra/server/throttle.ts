// Límite de peticiones por cubeta de fichas, como el de la etapa de API Gateway (lib/config.ts: apiThrottle 50/100 y
// deleteThrottle 2/5 en las rutas de borrado). Es un tope de protección del servidor; los límites por UID siguen en
// la tabla rate_limits, dentro de las funciones.

export interface ThrottleConfig {
  readonly rateLimit: number;
  readonly burstLimit: number;
}

export class TokenBucket {
  private tokens: number;
  private last: number;
  private readonly cfg: ThrottleConfig;
  private readonly now: () => number;

  constructor(cfg: ThrottleConfig, now: () => number = Date.now) {
    this.cfg = cfg;
    this.now = now;
    this.tokens = cfg.burstLimit;
    this.last = now();
  }

  /** Gasta una ficha si la hay. */
  take(): boolean {
    const t = this.now();
    this.tokens = Math.min(this.cfg.burstLimit, this.tokens + ((t - this.last) / 1000) * this.cfg.rateLimit);
    this.last = t;
    if (this.tokens < 1) return false;
    this.tokens -= 1;
    return true;
  }
}
