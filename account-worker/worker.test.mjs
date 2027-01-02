import { test } from "node:test";
import assert from "node:assert";
import { decideRole, hashPassword, sendWelcomeEmail, verifyPassword, validEmail, validPassword, welcomeEmailPayload } from "./worker.js";

test("Luis primário vira admin só no primeiro cadastro", () => {
  assert.equal(decideRole("luis@x.com", "luis@x.com", false), "admin");
  assert.equal(decideRole("luis@x.com", "luis@x.com", true), "user");
  assert.equal(decideRole("arthur@x.com", "luis@x.com", false), "user");
  assert.equal(decideRole("arthur@x.com", "", false), "user");
});
test("senha PBKDF2 verifica e rejeita errada", async () => {
  const { hash, salt } = await hashPassword("senha-forte-123");
  assert.equal(await verifyPassword("senha-forte-123", salt, hash), true);
  assert.equal(await verifyPassword("outra-senha", salt, hash), false);
});
test("validações básicas", () => {
  assert.equal(validEmail("a@b.com"), true);
  assert.equal(validEmail("sem-arroba"), false);
  assert.equal(validPassword("12345678"), true);
  assert.equal(validPassword("curta"), false);
});

test("boas-vindas: sem chave Brevo não inventa envio; com chave envia", async () => {
  const user = { email: "arthur@x.com", name: "Arthur" };
  assert.equal(await sendWelcomeEmail({}, user, async () => { throw new Error("não devia chamar"); }), false);
  let sent = null;
  const ok = await sendWelcomeEmail(
    { BREVO_API_KEY: "chave-teste", BREVO_SENDER_EMAIL: "zeus@x.com" }, user,
    async (url, opts) => { sent = { url, opts }; return { ok: true }; });
  assert.equal(ok, true);
  assert.match(sent.url, /api\.brevo\.com/);
  assert.equal(sent.opts.headers["api-key"], "chave-teste");
  const payload = welcomeEmailPayload({ BREVO_SENDER_EMAIL: "zeus@x.com" }, user);
  assert.match(payload.subject, /Bem-vindo ao ZEUS/);
  assert.match(payload.htmlContent, /Arthur/);
  // falha de rede não bloqueia cadastro
  assert.equal(await sendWelcomeEmail(
    { BREVO_API_KEY: "k", BREVO_SENDER_EMAIL: "z@x.com" }, user,
    async () => { throw new Error("rede"); }), false);
});
