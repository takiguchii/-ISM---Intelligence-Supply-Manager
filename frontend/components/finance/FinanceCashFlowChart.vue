<script setup lang="ts">
import { computed } from "vue";
import { Bar } from "vue-chartjs";
import { BarElement, CategoryScale, Chart as ChartJS, LinearScale, Tooltip } from "chart.js";
import { formatFinanceAxisValue, hasFinanceActivity } from "~/utils/financeChart";

ChartJS.register(CategoryScale, LinearScale, BarElement, Tooltip);
const props = defineProps<{ data: { month: string; revenue: number; expenses: number }[] }>();
const currency = (value: number) => value.toLocaleString("pt-BR", { style: "currency", currency: "BRL", maximumFractionDigits: 0 });
const hasData = computed(() => hasFinanceActivity(props.data.flatMap(item => [item.revenue, item.expenses])));
const chartData = computed(() => ({ labels: props.data.map(item => item.month), datasets: [{ label: "Entradas", data: props.data.map(item => item.revenue), backgroundColor: "#10b981", borderRadius: 5 }, { label: "Saídas", data: props.data.map(item => item.expenses), backgroundColor: "#f59e0b", borderRadius: 5 }] }));
const chartOptions = { responsive: true, maintainAspectRatio: false, plugins: { legend: { labels: { color: "#a1a1aa" } }, tooltip: { callbacks: { label: (ctx: any) => ` ${ctx.dataset.label}: ${currency(Number(ctx.raw))}` } } }, scales: { x: { ticks: { color: "#a1a1aa" }, grid: { display: false } }, y: { beginAtZero: true, ticks: { callback: (value: number | string) => formatFinanceAxisValue(value) } } } };
</script>

<template>
  <section class="rounded-2xl border border-zinc-200 dark:border-zinc-800/80 bg-white dark:bg-zinc-900/80 p-5 space-y-4">
    <div><h3 class="font-bold dark:text-white">Fluxo financeiro mensal</h3><p class="text-xs text-zinc-500">Pedidos pagos e lançamentos liquidados dos últimos 6 meses</p></div>
    <div v-if="hasData" class="h-64"><Bar :data="chartData" :options="chartOptions" /></div>
    <div v-else class="flex h-64 items-center justify-center rounded-xl bg-zinc-50 text-center text-sm text-zinc-500 dark:bg-zinc-800/50 dark:text-zinc-400">Sem movimentações financeiras nos últimos seis meses.</div>
  </section>
</template>
