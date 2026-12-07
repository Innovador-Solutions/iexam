import type {
  AdminRow,
  AdminSession,
  AuditDetail,
  AuditQuery,
  AuditRow,
  AuditVerifyResult,
  CreateAdminInput,
  InstitutionRow,
  LoginResponse,
  MfaSetupResponse,
  Overview,
} from "./types";

// The Super Admin console is served by the Api host under /api/console (its own cookie scheme).
const BASE = (import.meta.env.VITE_API_BASE as string | undefined) ?? "/api/console";

export class ApiException extends Error {
  constructor(
    public readonly code: string,
    message: string,
    public readonly status: number,
  ) {
    super(message);
    this.name = "ApiException";
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set("Accept", "application/json");
  if (init.body !== undefined) headers.set("Content-Type", "application/json");

  let res: Response;
  try {
    res = await fetch(`${BASE}${path}`, { ...init, headers, credentials: "include" });
  } catch {
    throw new ApiException("network", "Could not reach the server. Check your connection.", 0);
  }

  if (res.status === 401) throw new ApiException("unauthorized", "Your session has expired. Please sign in again.", 401);
  if (res.status === 403) throw new ApiException("forbidden", "Step-up verification is required for that action.", 403);
  if (res.status === 429) throw new ApiException("rate_limited", "Too many attempts. Please wait and try again.", 429);

  if (!res.ok) {
    let code = "error";
    let message = res.statusText || "Request failed.";
    try {
      const b = (await res.json()) as { title?: string; detail?: string; code?: string; message?: string };
      message = b.detail ?? b.message ?? b.title ?? message;
      code = b.code ?? code;
    } catch {
      /* non-JSON */
    }
    throw new ApiException(code, message, res.status);
  }

  if (res.status === 204) return undefined as T;
  const ct = res.headers.get("content-type") ?? "";
  if (!ct.includes("application/json")) return (await res.blob()) as unknown as T;
  return (await res.json()) as T;
}

function qs(params: Record<string, string | number | undefined>): string {
  const sp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== "") sp.set(k, String(v));
  }
  const s = sp.toString();
  return s ? `?${s}` : "";
}

export const api = {
  // --- Auth / session (mandatory TOTP MFA) ---
  login: (userName: string, password: string) =>
    request<LoginResponse>("/auth/login", { method: "POST", body: JSON.stringify({ userName, password }) }),
  mfaSetup: (ticket: string) =>
    request<MfaSetupResponse>("/auth/mfa/setup", { method: "POST", body: JSON.stringify({ ticket }) }),
  mfaEnable: (ticket: string, code: string) =>
    request<{ status: string }>("/auth/mfa/enable", { method: "POST", body: JSON.stringify({ ticket, code }) }),
  mfaVerify: (ticket: string, code: string) =>
    request<{ status: string }>("/auth/mfa/verify", { method: "POST", body: JSON.stringify({ ticket, code }) }),
  me: () => request<AdminSession>("/auth/me"),
  logout: () => request<void>("/auth/logout", { method: "POST" }),

  // --- Overview ---
  overview: () => request<Overview>("/overview"),

  // --- Administrators (sensitive mutations require a live step-up TOTP code) ---
  admins: () => request<AdminRow[]>("/admins"),
  createAdmin: (body: CreateAdminInput) =>
    request<{ publicId: string; userName: string }>("/admins", { method: "POST", body: JSON.stringify(body) }),
  setAdminStatus: (publicId: string, status: string, stepUpCode: string, reason?: string) =>
    request<{ publicId: string; status: string }>(`/admins/${publicId}/status`, {
      method: "POST",
      body: JSON.stringify({ status, stepUpCode, reason }),
    }),

  // --- Institutions (platform-wide) ---
  institutions: () => request<InstitutionRow[]>("/institutions"),
  setInstitutionStatus: (publicId: string, status: string, reason?: string) =>
    request<{ publicId: string; status: string }>(`/institutions/${publicId}/status`, {
      method: "POST",
      body: JSON.stringify({ status, reason }),
    }),

  // --- Audit (tamper-evident trail, platform scope) ---
  audit: (q: AuditQuery) =>
    request<AuditRow[]>(
      `/audit${qs({
        entityType: q.entityType,
        action: q.action,
        fromUtc: q.fromUtc,
        toUtc: q.toUtc,
        skip: q.skip,
        take: q.take,
      })}`,
    ),
  auditDetail: (id: number) => request<AuditDetail>(`/audit/${id}`),
  auditVerify: (fromUtc?: string, toUtc?: string) =>
    request<AuditVerifyResult>(`/audit/verify${qs({ fromUtc, toUtc })}`),
};
