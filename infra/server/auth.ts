// Verificación del ID token de Firebase Auth en el servidor propio: lo mismo que hace el autorizador JWT de API Gateway
// en AWS (lib/api-stack.ts): emisor https://securetoken.google.com/<proyecto>, audiencia <proyecto>, firma RS256 con
// las claves públicas de securetoken y vigencia (exp, nbf). Los claims pasan al evento como requestContext.authorizer.
import { createRemoteJWKSet, jwtVerify } from 'jose';
import type { JWTVerifyGetKey } from 'jose';

/** Claves públicas de los ID tokens de Firebase Auth (JWKS de securetoken). */
export const FIREBASE_ID_TOKEN_JWKS = 'https://www.googleapis.com/service_accounts/v1/jwk/securetoken@system.gserviceaccount.com';

export type Claims = Record<string, string>;

export interface IdTokenVerifier {
  /** Claims del token como cadenas (como los entrega API Gateway) o null si no vale. */
  verify(authorization: string | undefined): Promise<Claims | null>;
}

export function firebaseIdTokenVerifier(projectId: string, keys: JWTVerifyGetKey = createRemoteJWKSet(new URL(FIREBASE_ID_TOKEN_JWKS))): IdTokenVerifier {
  if (!projectId) throw new Error('Falta el proyecto de Firebase (AF_FIREBASE_PROJECT_ID).');
  return {
    async verify(authorization) {
      if (!authorization) return null;
      // API Gateway acepta el token con o sin «Bearer ».
      const token = authorization.replace(/^Bearer\s+/i, '').trim();
      if (!token) return null;
      try {
        const { payload } = await jwtVerify(token, keys, {
          issuer: `https://securetoken.google.com/${projectId}`,
          audience: projectId,
          algorithms: ['RS256'],
          requiredClaims: ['exp', 'iat', 'sub'],
        });
        if (typeof payload.sub !== 'string' || payload.sub.length === 0) return null;
        const claims: Claims = {};
        for (const [k, v] of Object.entries(payload)) {
          claims[k] = typeof v === 'string' ? v : JSON.stringify(v);
        }
        return claims;
      } catch {
        return null;
      }
    },
  };
}
