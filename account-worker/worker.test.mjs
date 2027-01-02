import { test } from "node:test";
import assert from "node:assert";
import { decideRole, hashPassword, verifyPassword, validEmail, validPassword } from "./worker.js";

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
