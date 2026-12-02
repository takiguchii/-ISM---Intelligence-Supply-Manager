import assert from "node:assert/strict";
import test from "node:test";
import { formatFinanceAxisValue, hasFinanceActivity } from "../../utils/financeChart.ts";

test("zeros e valores inválidos não são tratados como movimentação financeira", () => {
  assert.equal(hasFinanceActivity([0, 0, Number.NaN]), false);
});

test("uma movimentação positiva ou negativa mantém o gráfico ativo", () => {
  assert.equal(hasFinanceActivity([0, 125.5]), true);
  assert.equal(hasFinanceActivity([0, -40]), true);
});

test("a escala monetária não arredonda valores menores que mil para zero", () => {
  const formatted = formatFinanceAxisValue(550);
  assert.match(formatted, /550/);
  assert.doesNotMatch(formatted, /0k/);
});

test("a escala compacta valores altos sem perder a unidade monetária", () => {
  assert.match(formatFinanceAxisValue(5500), /R\$/);
});
