<script setup lang="ts">
import { computed } from "vue";
import { Bar } from "vue-chartjs";
import { BarElement, CategoryScale, Chart as ChartJS, LinearScale, Tooltip } from "chart.js";
import ChartOnVisible from "~/components/dashboard/ChartOnVisible.vue";

ChartJS.register(CategoryScale, LinearScale, BarElement, Tooltip);

const categories = [
  { name: "Hambúrgueres", growth: 28 },
  { name: "Pizzas", growth: 17 },
  { name: "Açaí", growth: 12 },
  { name: "Comida japonesa", growth: 8 },
];

const chartData = computed(() => ({
  labels: categories.map((item) => item.name),
  datasets: [{
    label: "Crescimento ilustrativo",
    data: categories.map((item) => item.growth),
    backgroundColor: ["#f97316", "#fb923c", "#fdba74", "#fed7aa"],
    borderRadius: 8,
    barThickness: 18,
  }],
}));

const chartOptions = {
  indexAxis: "y" as const,
  responsive: true,
  maintainAspectRatio: false,
  plugins: {
    legend: { display: false },
    tooltip: {
      callbacks: { label: (context: any) => ` +${context.raw}% no período (demonstração)` },
    },
  },
  scales: {
    x: {
      beginAtZero: true,
      max: 35,
      grid: { color: "rgba(161, 161, 170, 0.14)" },
      ticks: { color: "#a1a1aa", callback: (value: number | string) => `${value}%` },
    },
    y: { grid: { display: false }, ticks: { color: "#a1a1aa", font: { size: 11 } } },
  },
};
</script>

<template>
  <article class="flex h-full flex-col rounded-2xl border border-zinc-200 bg-white p-5 shadow-sm transition-colors dark:border-zinc-800 dark:bg-zinc-900 sm:p-6">
    <header class="mb-5 flex items-start justify-between gap-3">
      <div>
        <p class="text-[11px] font-semibold uppercase tracking-[.16em] text-orange-600 dark:text-orange-300">Tendências regionais</p>
        <h3 class="mt-1 text-base font-bold text-zinc-900 dark:text-white">Categorias em alta</h3>
        <p class="mt-1 text-xs text-zinc-500 dark:text-zinc-400">Variação ilustrativa nos últimos 30 dias</p>
      </div>
    </header>
    <ChartOnVisible class="h-56 w-full sm:h-64">
      <Bar :data="chartData" :options="chartOptions" />
    </ChartOnVisible>
    <p class="mt-4 border-t border-zinc-100 pt-3 text-[11px] leading-relaxed text-zinc-500 dark:border-zinc-800 dark:text-zinc-400">
      Centro de São Paulo · valores ilustrativos, sem volume real de vendas.
    </p>
  </article>
</template>
