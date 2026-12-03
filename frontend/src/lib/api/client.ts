/**
 * Typed fetch wrapper for the backend. All calls go to same-origin `/api/*`
 * (proxied by Next.js) with the httpOnly session cookie.
 */

export interface ProblemDetails {
  title?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly fieldErrors: Record<string, string[]>;

  constructor(status: number, problem: ProblemDetails) {
    super(problem.title || defaultMessage(status));
    this.name = "ApiError";
    this.status = status;
    this.code = problem.code ?? (status === 0 ? "network_error" : "http_error");
    this.fieldErrors = normaliseFieldErrors(problem.errors);
  }

  get isUnauthorized() { return this.status === 401; }
  get isNetwork() { return this.status === 0; }
  get isAiNotConfigured() { return this.code === "ai_not_configured"; }
}

function normaliseFieldErrors(errors?: Record<string, string[]>) {
  const out: Record<string, string[]> = {};
  if (!errors) return out;
  for (const [k, v] of Object.entries(errors)) {
    const key = k.charAt(0).toLowerCase() + k.slice(1);
    out[key] = v;
  }
  return out;
}

function defaultMessage(status: number) {
  if (status === 0) return "Không thể kết nối máy chủ. Kiểm tra kết nối mạng và thử lại.";
  if (status === 401) return "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.";
  if (status === 403) return "Bạn không có quyền thực hiện thao tác này.";
  if (status === 404) return "Không tìm thấy dữ liệu.";
  if (status === 429) return "Bạn thao tác quá nhanh. Vui lòng thử lại sau.";
  if (status >= 500) return "Máy chủ đang gặp sự cố. Vui lòng thử lại sau.";
  return "Đã có lỗi xảy ra.";
}

type Body = BodyInit | object | undefined;

interface RequestOptions extends Omit<RequestInit, "body"> {
  body?: Body;
  timeoutMs?: number;
}

let onUnauthorized: (() => void) | null = null;
/** Registered by the session provider: redirect to /login when a session expires. */
export function setUnauthorizedHandler(fn: (() => void) | null) {
  onUnauthorized = fn;
}

async function request<T>(path: string, opts: RequestOptions = {}): Promise<T> {
  const { body, timeoutMs = 30_000, headers, ...rest } = opts;
  const isJson = body !== undefined && !(body instanceof FormData) && !(body instanceof Blob) && typeof body !== "string";

  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(new DOMException("timeout", "TimeoutError")), timeoutMs);
  if (rest.signal) rest.signal.addEventListener("abort", () => controller.abort(rest.signal?.reason));

  let res: Response;
  try {
    res = await fetch(`/api${path}`, {
      credentials: "same-origin",
      ...rest,
      signal: controller.signal,
      headers: { Accept: "application/json", ...(isJson ? { "Content-Type": "application/json" } : {}), ...headers },
      body: isJson ? JSON.stringify(body) : (body as BodyInit | undefined),
    });
  } catch (e) {
    const timedOut = e instanceof DOMException && (e.name === "TimeoutError" || controller.signal.reason?.name === "TimeoutError");
    throw new ApiError(0, {
      title: timedOut ? "Yêu cầu mất quá nhiều thời gian. Vui lòng thử lại." : undefined,
      code: timedOut ? "timeout" : "network_error",
    });
  } finally {
    clearTimeout(timer);
  }

  if (res.status === 204) return undefined as T;

  const text = await res.text();
  const data = text ? safeJson(text) : undefined;

  if (!res.ok) {
    const err = new ApiError(res.status, (data as ProblemDetails) ?? {});
    if (res.status === 401 && onUnauthorized && !path.startsWith("/auth/")) onUnauthorized();
    throw err;
  }
  return data as T;
}

function safeJson(text: string): unknown {
  try { return JSON.parse(text); } catch { return { title: text.slice(0, 200) }; }
}

export const api = {
  get: <T>(path: string, opts?: RequestOptions) => request<T>(path, { ...opts, method: "GET" }),
  post: <T>(path: string, body?: Body, opts?: RequestOptions) => request<T>(path, { ...opts, method: "POST", body }),
  put: <T>(path: string, body?: Body, opts?: RequestOptions) => request<T>(path, { ...opts, method: "PUT", body }),
  patch: <T>(path: string, body?: Body, opts?: RequestOptions) => request<T>(path, { ...opts, method: "PATCH", body }),
  delete: <T>(path: string, body?: Body, opts?: RequestOptions) => request<T>(path, { ...opts, method: "DELETE", body }),
};

export function errorMessage(e: unknown): string {
  if (e instanceof ApiError) return e.message;
  if (e instanceof Error) return e.message;
  return "Đã có lỗi xảy ra.";
}
