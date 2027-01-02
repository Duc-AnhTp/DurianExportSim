export interface PreviewEnv {
  ASSETS: Fetcher;
  APP_VERSION: string;
}

function secHeaders(h: Headers): Headers {
  h.set("X-Content-Type-Options", "nosniff");
  h.set("Referrer-Policy", "strict-origin-when-cross-origin");
  h.set("X-Frame-Options", "SAMEORIGIN");
  return h;
}

function jsonRes(body: unknown, status = 200): Response {
  const h = secHeaders(new Headers({
    "Content-Type": "application/json; charset=utf-8",
    "Cache-Control": "no-store",
    "X-PortTrip-Build": "porttrip-autodrive-preview",
  }));
  return new Response(JSON.stringify(body), { status, headers: h });
}

async function streamWasm(request: Request, env: PreviewEnv): Promise<Response> {
  const mRes = await env.ASSETS.fetch(new Request(new URL("/game/Build/wasm-manifest.json", request.url)));
  if (!mRes.ok) return env.ASSETS.fetch(request);
  const manifest = (await mRes.json()) as { totalBytes: number; parts: Array<{ path: string; bytes: number }> };
  const h = secHeaders(new Headers({
    "Content-Type": "application/wasm",
    "Cache-Control": "public, max-age=300, must-revalidate",
    "X-PortTrip-Build": env.APP_VERSION || "porttrip-autodrive-preview",
  }));
  if (request.method === "HEAD") {
    h.set("Content-Length", String(manifest.totalBytes));
    return new Response(null, { status: 200, headers: h });
  }
  const origin = new URL(request.url).origin;
  const { readable, writable } = new TransformStream<Uint8Array, Uint8Array>();
  (async () => {
    try {
      for (const part of manifest.parts) {
        const res = await env.ASSETS.fetch(new Request(new URL(part.path, origin)));
        if (!res.ok || !res.body) throw new Error(`Missing wasm part ${part.path}`);
        await res.body.pipeTo(writable, { preventClose: true });
      }
      await writable.close();
    } catch (err) {
      try { await writable.abort(err); } catch {}
    }
  })();
  return new Response(readable, { status: 200, headers: h });
}

async function noCacheHtml(request: Request, env: PreviewEnv, assetPath: string): Promise<Response> {
  const origin = new URL(request.url).origin;
  const res = await env.ASSETS.fetch(new Request(new URL(assetPath, origin), { method: "GET" }));
  const h = secHeaders(new Headers(res.headers));
  h.set("Content-Type", "text/html; charset=utf-8");
  h.set("Cache-Control", "no-store, no-cache, must-revalidate, max-age=0");
  h.set("CDN-Cache-Control", "no-store");
  h.set("Pragma", "no-cache");
  h.set("X-PortTrip-Build", env.APP_VERSION || "porttrip-autodrive-preview");
  if (request.method === "HEAD") return new Response(null, { status: res.status, headers: h });
  return new Response(res.body, { status: res.status, headers: h });
}

export default {
  async fetch(request: Request, env: PreviewEnv): Promise<Response> {
    const url = new URL(request.url);
    const p = url.pathname;
    if (request.method === "OPTIONS" && p.startsWith("/api/")) {
      return new Response(null, { status: 204, headers: secHeaders(new Headers()) });
    }
    if ((p === "/" || p === "/index.html") && (request.method === "GET" || request.method === "HEAD")) {
      return new Response(null, {
        status: 302,
        headers: secHeaders(new Headers({ Location: `${url.origin}/game/${url.search}`, "Cache-Control": "no-store" })),
      });
    }
    if (p === "/game" && (request.method === "GET" || request.method === "HEAD")) {
      return new Response(null, {
        status: 302,
        headers: secHeaders(new Headers({ Location: `${url.origin}/game/${url.search}`, "Cache-Control": "no-store" })),
      });
    }
    if ((p === "/game/" || p === "/game/index.html") && (request.method === "GET" || request.method === "HEAD")) {
      return noCacheHtml(request, env, "/game/index.html");
    }
    if (p.startsWith("/game/Build/") && p.endsWith(".wasm") && (request.method === "GET" || request.method === "HEAD")) {
      return streamWasm(request, env);
    }
    if (p === "/api/health") {
      return jsonRes({ ok: true, version: env.APP_VERSION, preview: true, d1: "isolated-none", totalSessions: 0 });
    }
    if (p === "/api/sessions" && request.method === "POST") {
      return jsonRes({ ok: true, preview: true, stored: false, message: "AutoDrive preview: production D1 untouched." }, 200);
    }
    if (p === "/api/stats") {
      return jsonRes({ ok: true, preview: true, totalSessions: 0, avgNetProfit: 0 });
    }
    if (p === "/api/leaderboard" || p === "/api/ledger") {
      return jsonRes({ ok: true, preview: true, rows: [], items: [] });
    }
    if (p === "/api/download/info") {
      return jsonRes({ ok: false, error: "PREVIEW_WEBGL_ONLY" }, 404);
    }
    if (p.startsWith("/api/")) {
      return jsonRes({ ok: false, error: "PREVIEW_NOT_FOUND" }, 404);
    }
    return env.ASSETS.fetch(request);
  },
};
