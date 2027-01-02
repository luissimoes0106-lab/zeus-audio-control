// ZEUS Accounts — backend mínimo (Cloudflare Worker + D1 isolado).
// Papéis: "admin" (Luis, primário) e "user" (Arthur e demais usuários).
// Cadastro: o primeiro cadastro com o e-mail de BOOTSTRAP_ADMIN_EMAIL
// (variável do Worker, fora do repo) vira admin — só esse e-mail, ninguém
// mais vira admin por ordem de chegada. Código de convite é OPCIONAL
// (Luis, 2027-01-02): sem convite cadastra como usuário comum; com
// convite válido também, e o código é consumido. Nenhuma senha passa por
// chat/repo. Senhas: PBKDF2-SHA256 100k + salt aleatório.
// Sessões: token aleatório, só o hash fica no banco, revogável no logout.

const PBKDF2_ITERATIONS = 100000;
const SESSION_DAYS = 30;
const INVITE_DAYS = 14;
const RATE_WINDOW_MS = 15 * 60 * 1000;
const RATE_MAX = 10;

const enc = new TextEncoder();
const b64 = (buf) => btoa(String.fromCharCode(...new Uint8Array(buf)));
const unb64 = (s) => Uint8Array.from(atob(s), (c) => c.charCodeAt(0));
const hex = (buf) => [...new Uint8Array(buf)].map((b) => b.toString(16).padStart(2, "0")).join("");

export function normalizeEmail(email) {
  return String(email || "").trim().toLowerCase();
}
export function validEmail(email) {
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(normalizeEmail(email));
}
export function validPassword(password) {
  return typeof password === "string" && password.length >= 8 && password.length <= 200;
}
// Quem vira admin: só o e-mail primário configurado, e só se ainda não
// existir admin. Todo o resto é usuário comum (via convite).
export function decideRole(email, bootstrapAdminEmail, adminExists) {
  if (!adminExists && bootstrapAdminEmail &&
      normalizeEmail(email) === normalizeEmail(bootstrapAdminEmail)) return "admin";
  return "user";
}

export async function hashPassword(password, saltB64) {
  const salt = saltB64 ? unb64(saltB64) : crypto.getRandomValues(new Uint8Array(16));
  const key = await crypto.subtle.importKey("raw", enc.encode(password), "PBKDF2", false, ["deriveBits"]);
  const bits = await crypto.subtle.deriveBits(
    { name: "PBKDF2", hash: "SHA-256", salt, iterations: PBKDF2_ITERATIONS }, key, 256);
  return { hash: b64(bits), salt: b64(salt) };
}
export async function verifyPassword(password, saltB64, expectedB64) {
  const { hash } = await hashPassword(password, saltB64);
  if (hash.length !== expectedB64.length) return false;
  let diff = 0;
  for (let i = 0; i < hash.length; i++) diff |= hash.charCodeAt(i) ^ expectedB64.charCodeAt(i);
  return diff === 0;
}
export async function sha256Hex(text) {
  return hex(await crypto.subtle.digest("SHA-256", enc.encode(text)));
}
function randomToken(bytes = 32) {
  return hex(crypto.getRandomValues(new Uint8Array(bytes)));
}

// E-mail de boas-vindas via Brevo (grátis, sem domínio próprio: remetente
// é um e-mail verificado na conta Brevo do Luis). Chave e remetente só em
// segredo/variável do Worker (BREVO_API_KEY, BREVO_SENDER_EMAIL,
// BREVO_SENDER_NAME opcional) — nunca no repo/chat. Sem chave configurada,
// cadastro segue normal e emailSent=false (não inventa envio).
export function welcomeEmailPayload(env, user) {
  const nome = (user.name || "").trim() || user.email.split("@")[0];
  return {
    sender: { email: env.BREVO_SENDER_EMAIL, name: env.BREVO_SENDER_NAME || "ZEUS Audio Control" },
    to: [{ email: user.email, name: nome }],
    subject: "Bem-vindo ao ZEUS Audio Control 🎧",
    htmlContent: `<div style="font-family:Arial,sans-serif;background:#09090b;color:#fff;padding:32px;border-radius:16px;max-width:520px;margin:auto">
      <h1 style="margin:0 0 8px">Bem-vindo ao ZEUS, ${nome}!</h1>
      <p style="color:#bbb;line-height:1.6">Sua conta ZEUS foi criada com o e-mail <b style="color:#fff">${user.email}</b>.
      No aplicativo você fica logado no PC, com perfis prontos pra jogar e pra call, e atualização com 1 clique.</p>
      <p><a href="https://luissimoes0106-lab.github.io/zeus-audio-control/" style="display:inline-block;background:#ed173c;color:#fff;font-weight:bold;padding:14px 28px;border-radius:12px;text-decoration:none">Baixar o ZEUS</a></p>
      <p style="color:#777;font-size:13px">Se não foi você que criou esta conta, ignore este e-mail.</p></div>`,
    textContent: `Bem-vindo ao ZEUS, ${nome}! Sua conta foi criada com ${user.email}. Baixe em https://luissimoes0106-lab.github.io/zeus-audio-control/`,
  };
}
export async function sendWelcomeEmail(env, user, fetchFn = fetch) {
  if (!env.BREVO_API_KEY || !env.BREVO_SENDER_EMAIL) return false;
  try {
    const res = await fetchFn("https://api.brevo.com/v3/smtp/email", {
      method: "POST",
      headers: { "Content-Type": "application/json", "api-key": env.BREVO_API_KEY },
      body: JSON.stringify(welcomeEmailPayload(env, user)),
    });
    return res.ok;
  } catch { return false; } // e-mail falhar nunca bloqueia o cadastro
}

const CORS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Methods": "GET,POST,OPTIONS",
  "Access-Control-Allow-Headers": "Content-Type,Authorization",
};
function json(data, status = 200) {
  return new Response(JSON.stringify(data), {
    status, headers: { "Content-Type": "application/json", ...CORS },
  });
}
const fail = (status, error) => json({ ok: false, error }, status);

async function rateLimited(db, bucket) {
  const now = Date.now();
  const row = await db.prepare("SELECT count, window_start FROM rate_limits WHERE bucket=?")
    .bind(bucket).first();
  if (!row || now - row.window_start > RATE_WINDOW_MS) {
    await db.prepare("INSERT OR REPLACE INTO rate_limits(bucket,count,window_start) VALUES(?,1,?)")
      .bind(bucket, now).run();
    return false;
  }
  if (row.count >= RATE_MAX) return true;
  await db.prepare("UPDATE rate_limits SET count=count+1 WHERE bucket=?").bind(bucket).run();
  return false;
}

async function createSession(db, userId) {
  const token = randomToken();
  const expires = Date.now() + SESSION_DAYS * 86400000;
  await db.prepare("INSERT INTO sessions(token_hash,user_id,expires_at,created_at) VALUES(?,?,?,?)")
    .bind(await sha256Hex(token), userId, expires, Date.now()).run();
  return { token, expiresAt: expires };
}

async function currentUser(request, db) {
  const auth = request.headers.get("Authorization") || "";
  const token = auth.startsWith("Bearer ") ? auth.slice(7) : "";
  if (!token) return null;
  const row = await db.prepare(
    `SELECT u.id,u.email,u.name,u.role,s.expires_at FROM sessions s
     JOIN users u ON u.id=s.user_id WHERE s.token_hash=?`)
    .bind(await sha256Hex(token)).first();
  if (!row || row.expires_at < Date.now()) return null;
  return { id: row.id, email: row.email, name: row.name, role: row.role };
}

async function latestDownload() {
  const res = await fetch(
    "https://api.github.com/repos/luissimoes0106-lab/zeus-audio-control/releases?per_page=5",
    { headers: { "User-Agent": "zeus-accounts" } });
  if (!res.ok) return null;
  for (const rel of await res.json()) {
    if (rel.draft) continue;
    const asset = (rel.assets || []).find((a) => /Setup-x64\.exe$/i.test(a.name));
    if (asset) return { version: rel.tag_name, url: asset.browser_download_url, name: asset.name };
  }
  return null;
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    const db = env.DB;
    if (request.method === "OPTIONS") return new Response(null, { headers: CORS });
    const ip = request.headers.get("CF-Connecting-IP") || "unknown";
    let body = {};
    if (request.method === "POST") {
      try { body = await request.json(); } catch { return fail(400, "JSON inválido."); }
    }

    try {
      if (url.pathname === "/api/health") return json({ ok: true, service: "zeus-accounts" });

      if (url.pathname === "/api/register" && request.method === "POST") {
        if (await rateLimited(db, `register:${ip}`)) return fail(429, "Muitas tentativas. Espera 15 minutos.");
        const email = normalizeEmail(body.email);
        const name = String(body.name || "").trim().slice(0, 80);
        if (!validEmail(email)) return fail(400, "E-mail inválido.");
        if (!validPassword(body.password)) return fail(400, "Senha precisa ter pelo menos 8 caracteres.");
        const existing = await db.prepare("SELECT id FROM users WHERE email=?").bind(email).first();
        if (existing) return fail(409, "Já existe conta com esse e-mail. Faz login.");
        const admin = await db.prepare("SELECT id FROM users WHERE role='admin' LIMIT 1").first();
        const role = decideRole(email, env.BOOTSTRAP_ADMIN_EMAIL, !!admin);
        // Convite opcional: vazio cadastra direto como usuário comum.
        // Se preencher, o código precisa ser válido (evita erro de digitação
        // passar despercebido) e é consumido no cadastro.
        let invite = null;
        const code = String(body.inviteCode || "").trim().toUpperCase();
        if (code) {
          invite = await db.prepare(
            "SELECT id,role,expires_at,used_by FROM invites WHERE code_hash=?")
            .bind(await sha256Hex(code)).first();
          if (!invite || invite.used_by || invite.expires_at < Date.now())
            return fail(403, "Código de convite inválido, usado ou vencido. Apaga o código pra cadastrar sem convite.");
        }
        const { hash, salt } = await hashPassword(body.password);
        const id = crypto.randomUUID();
        await db.prepare(
          "INSERT INTO users(id,email,name,role,password_hash,password_salt,created_at) VALUES(?,?,?,?,?,?,?)")
          .bind(id, email, name, role, hash, salt, Date.now()).run();
        if (invite) await db.prepare("UPDATE invites SET used_by=?,used_at=? WHERE id=?")
          .bind(id, Date.now(), invite.id).run();
        const session = await createSession(db, id);
        const emailSent = await sendWelcomeEmail(env, { email, name });
        return json({ ok: true, user: { id, email, name, role }, emailSent, ...session });
      }

      if (url.pathname === "/api/login" && request.method === "POST") {
        const email = normalizeEmail(body.email);
        if (await rateLimited(db, `login:${ip}:${email}`)) return fail(429, "Muitas tentativas. Espera 15 minutos.");
        const user = await db.prepare("SELECT * FROM users WHERE email=?").bind(email).first();
        if (!user || !(await verifyPassword(String(body.password || ""), user.password_salt, user.password_hash)))
          return fail(401, "E-mail ou senha incorretos.");
        const session = await createSession(db, user.id);
        return json({ ok: true, user: { id: user.id, email: user.email, name: user.name, role: user.role }, ...session });
      }

      if (url.pathname === "/api/me" && request.method === "GET") {
        const user = await currentUser(request, db);
        return user ? json({ ok: true, user }) : fail(401, "Não logado.");
      }

      if (url.pathname === "/api/logout" && request.method === "POST") {
        const auth = request.headers.get("Authorization") || "";
        const token = auth.startsWith("Bearer ") ? auth.slice(7) : "";
        if (token) await db.prepare("DELETE FROM sessions WHERE token_hash=?")
          .bind(await sha256Hex(token)).run();
        return json({ ok: true });
      }

      // Admin (Luis) cria convite — Arthur entra como usuário comum.
      if (url.pathname === "/api/admin/invites" && request.method === "POST") {
        const user = await currentUser(request, db);
        if (!user) return fail(401, "Não logado.");
        if (user.role !== "admin") return fail(403, "Só o admin cria convite.");
        const code = "ZEUS-" + randomToken(5).toUpperCase();
        const expires = Date.now() + INVITE_DAYS * 86400000;
        await db.prepare(
          "INSERT INTO invites(id,code_hash,role,created_by,expires_at,created_at) VALUES(?,?,?,?,?,?)")
          .bind(crypto.randomUUID(), await sha256Hex(code), "user", user.id, expires, Date.now()).run();
        return json({ ok: true, inviteCode: code, role: "user", expiresAt: expires });
      }

      if (url.pathname === "/api/admin/users" && request.method === "GET") {
        const user = await currentUser(request, db);
        if (!user || user.role !== "admin") return fail(403, "Só o admin vê usuários.");
        const { results } = await db.prepare(
          "SELECT email,name,role,created_at FROM users ORDER BY created_at").all();
        return json({ ok: true, users: results });
      }

      // Download liberado pra quem está logado (página e app usam).
      if (url.pathname === "/api/download" && request.method === "GET") {
        const user = await currentUser(request, db);
        if (!user) return fail(401, "Faz login pra baixar o ZEUS.");
        const dl = await latestDownload();
        return dl ? json({ ok: true, ...dl }) : fail(502, "Não achei a versão pra baixar agora.");
      }

      return fail(404, "Rota não encontrada.");
    } catch (error) {
      return fail(500, "Erro interno. Tenta de novo.");
    }
  },
};
