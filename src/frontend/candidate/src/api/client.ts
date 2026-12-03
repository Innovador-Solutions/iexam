import type {
  HeartbeatResponse,
  LoginResponse,
  PaperResponse,
  RealLoginRequest,
  SaveAnswersRequest,
  SaveResponse,
  StartResponse,
  SubmitResponse,
} from "./types";

const BASE = (import.meta.env.VITE_EXAM_API_BASE as string | undefined) ?? "/exam-api/v1";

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

async function request<T>(path: string, init: RequestInit, token?: string): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set("Accept", "application/json");
  if (init.body !== undefined) {
    headers.set("Content-Type", "application/json");
  }
  if (token) {
    headers.set("Authorization", `Bearer ${token}`);
  }

  let res: Response;
  try {
    res = await fetch(`${BASE}${path}`, { ...init, headers });
  } catch {
    throw new ApiException("network", "Could not reach the examination server. Check your connection.", 0);
  }

  if (res.status === 429) {
    throw new ApiException("rate_limited", "Too many attempts. Please wait a moment and try again.", 429);
  }

  if (!res.ok) {
    // ProblemDetails or a plain message; fall back to status text.
    let code = "error";
    let message = res.statusText || "Request failed.";
    try {
      const body = (await res.json()) as { title?: string; detail?: string; code?: string; message?: string };
      message = body.detail ?? body.message ?? body.title ?? message;
      code = body.code ?? code;
    } catch {
      /* non-JSON body */
    }
    throw new ApiException(code, message, res.status);
  }

  if (res.status === 204) {
    return undefined as T;
  }
  return (await res.json()) as T;
}

export const api = {
  login: (body: RealLoginRequest) =>
    request<LoginResponse>("/real/auth/login", { method: "POST", body: JSON.stringify(body) }),

  start: (token: string) =>
    request<StartResponse>("/real/attempt/start", { method: "POST" }, token),

  paper: (token: string, attemptId: number) =>
    request<PaperResponse>(`/attempt/${attemptId}/paper`, { method: "GET" }, token),

  saveAnswers: (token: string, attemptId: number, body: SaveAnswersRequest) =>
    request<SaveResponse>(`/attempt/${attemptId}/answers`, { method: "PUT", body: JSON.stringify(body) }, token),

  heartbeat: (token: string, attemptId: number) =>
    request<HeartbeatResponse>(`/attempt/${attemptId}/heartbeat`, { method: "POST" }, token),

  submit: (token: string, attemptId: number) =>
    request<SubmitResponse>(`/real/attempt/${attemptId}/submit`, { method: "POST" }, token),
};
