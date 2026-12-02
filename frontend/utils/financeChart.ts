export function hasFinanceActivity(values: number[]): boolean {
  return values.some(value => Number.isFinite(value) && value !== 0);
}

export function formatFinanceAxisValue(value: number | string): string {
  const amount = Number(value);
  if (!Number.isFinite(amount)) return "R$ 0";

  return new Intl.NumberFormat("pt-BR", {
    style: "currency",
    currency: "BRL",
    notation: "compact",
    maximumFractionDigits: 1
  }).format(amount);
}
