<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useMenuCatalog } from '~/composables/useMenuCatalog'
import { productService, type ProductResponse } from '~/services/modules/stock/productService'
import type { DishDto } from '~/services/modules/menu/menuService'

const { dishes, categories, categoryNames, loading, error, refresh } = useMenuCatalog()
const search = ref('')
const category = ref('')
const onlyActive = ref(false)

// Produtos do estoque para exibir nomes e unidades dos ingredientes da ficha técnica
const products = ref<Map<number, ProductResponse>>(new Map())

onMounted(async () => {
  try {
    const list = await productService.getAll()
    const map = new Map<number, ProductResponse>()
    for (const p of list) {
      map.set(p.id, p)
    }
    products.value = map
  } catch {
    // Caso offline ou sem permissão de estoque, a visualização básica do prato continua íntegra
  }
})

// Modal de detalhes do prato
const selectedDish = ref<DishDto | null>(null)
const detailsOpen = ref(false)

function openDetails(dish: DishDto) {
  selectedDish.value = dish
  detailsOpen.value = true
}

const normalize = (value: string) => value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim()

const filtered = computed(() => dishes.value.filter(dish => {
  if (onlyActive.value && !dish.isActive) return false
  if (category.value && dish.categoryId !== Number(category.value)) return false

  const term = normalize(search.value)
  if (!term) return true

  const categoryName = categoryNames.value.get(dish.categoryId ?? 0) ?? ''
  return normalize(`${dish.name} ${dish.description ?? ''} ${categoryName}`).includes(term)
}))

const money = (value: number) => value.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })
</script>

<template>
  <div class="mx-auto w-full max-w-7xl space-y-6 px-4 py-8 text-zinc-900 dark:text-zinc-100 sm:px-6">
    <!-- Header -->
    <header class="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
      <div>
        <p class="text-xs font-semibold uppercase tracking-widest text-indigo-600 dark:text-indigo-400">Consulta da Cozinha</p>
        <h1 class="mt-1 text-3xl font-extrabold tracking-tight">Cardápio</h1>
        <p class="mt-1 text-sm text-zinc-500 dark:text-zinc-400">
          Consulte fotos, receitas, ingredientes, descrições e disponibilidade dos pratos do restaurante.
        </p>
      </div>
      <div class="flex flex-wrap gap-3">
        <NuxtLink to="/cozinha" class="inline-flex items-center gap-1.5 rounded-xl border border-zinc-300 bg-white px-4 py-2 text-sm font-semibold text-zinc-700 shadow-sm transition hover:bg-zinc-50 dark:border-zinc-700 dark:bg-zinc-800 dark:text-zinc-200 dark:hover:bg-zinc-750">
          <el-icon><ArrowLeft /></el-icon>
          Voltar à Cozinha
        </NuxtLink>
        <el-button type="primary" :loading="loading" class="!rounded-xl !px-4 !py-2 font-semibold shadow-sm" @click="refresh">
          <el-icon class="mr-1.5"><Refresh /></el-icon>
          Atualizar Cardápio
        </el-button>
      </div>
    </header>

    <!-- Feedback de Erro -->
    <el-alert v-if="error" :title="error" type="error" show-icon :closable="false" class="!rounded-xl" />

    <!-- Barra de Filtros e Busca -->
    <section class="flex flex-col gap-4 rounded-2xl border border-zinc-200 bg-white p-4 shadow-sm dark:border-zinc-800 dark:bg-zinc-900 md:flex-row md:items-center md:justify-between">
      <div class="relative flex-1 max-w-md">
        <el-input
          v-model="search"
          clearable
          placeholder="Buscar prato por nome, descrição ou categoria..."
          aria-label="Buscar prato"
        >
          <template #prefix>
            <el-icon class="text-zinc-400"><Search /></el-icon>
          </template>
        </el-input>
      </div>

      <div class="flex flex-wrap items-center gap-3">
        <el-select v-model="category" placeholder="Todas as categorias" class="w-48" clearable>
          <el-option label="Todas as categorias" value="" />
          <el-option v-for="group in categories" :key="group.id" :label="group.name" :value="String(group.id)" />
        </el-select>

        <button
          type="button"
          :class="[
            'px-3.5 py-2 rounded-xl text-xs font-semibold transition-all border',
            onlyActive
              ? 'bg-emerald-600 text-white border-emerald-600 shadow-sm'
              : 'bg-zinc-100 text-zinc-600 border-zinc-200 hover:bg-zinc-200 dark:bg-zinc-800 dark:text-zinc-300 dark:border-zinc-700'
          ]"
          @click="onlyActive = !onlyActive"
        >
          {{ onlyActive ? '✓ Apenas disponíveis' : 'Todos os status' }}
        </button>
      </div>
    </section>

    <!-- Informações de Contagem -->
    <div v-if="!loading" class="flex items-center justify-between px-1 text-xs text-zinc-500 dark:text-zinc-400">
      <p>Exibindo <strong>{{ filtered.length }}</strong> de {{ dishes.length }} pratos cadastrados</p>
    </div>

    <!-- Loading e Vazio -->
    <p v-if="loading" role="status" class="py-12 text-center text-sm text-zinc-500">
      Carregando cardápio...
    </p>
    <div v-else-if="!error && !filtered.length" class="flex flex-col items-center justify-center rounded-2xl border border-dashed border-zinc-300 p-12 text-center dark:border-zinc-800">
      <el-icon :size="36" class="text-zinc-400"><Tickets /></el-icon>
      <h3 class="mt-3 text-base font-semibold">Nenhum prato encontrado</h3>
      <p class="mt-1 text-sm text-zinc-500">Tente ajustar a busca ou os filtros selecionados.</p>
    </div>

    <!-- Grid de Cards do Cardápio -->
    <div v-else class="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
      <article
        v-for="dish in filtered"
        :key="dish.id"
        class="group flex flex-col justify-between overflow-hidden rounded-2xl border border-zinc-200 bg-white shadow-sm transition-all duration-200 hover:border-indigo-500/40 hover:shadow-md dark:border-zinc-800 dark:bg-zinc-900"
      >
        <div>
          <!-- Foto do Prato -->
          <div class="relative h-48 w-full overflow-hidden bg-zinc-100 dark:bg-zinc-950">
            <img
              v-if="dish.urlImage"
              :src="dish.urlImage"
              :alt="dish.name"
              class="h-full w-full object-cover transition-transform duration-500 group-hover:scale-105"
            />
            <div v-else class="flex h-full w-full items-center justify-center text-zinc-400 dark:text-zinc-600">
              <svg class="h-14 w-14 opacity-50" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="1.3" d="M12 8c-2.21 0-4 1.343-4 3s1.79 3 4 3 4-1.343 4-3-1.79-3-4-3Zm0 0V5m0 9v5m-7-8H2m20 0h-3" />
              </svg>
            </div>

            <!-- Badges sobre a Foto -->
            <div class="absolute top-3 left-3 flex flex-wrap gap-1.5">
              <span
                :class="[
                  'px-2.5 py-1 rounded-full text-[11px] font-bold uppercase tracking-wider backdrop-blur-md border shadow-sm',
                  dish.isActive
                    ? 'bg-emerald-950/85 text-emerald-300 border-emerald-800/60'
                    : 'bg-zinc-900/85 text-zinc-300 border-zinc-700/60'
                ]"
              >
                {{ dish.isActive ? 'Disponível' : 'Indisponível' }}
              </span>
              <span
                v-if="dish.highlight"
                class="rounded-full border border-amber-800/60 bg-amber-950/85 px-2.5 py-1 text-[11px] font-bold uppercase tracking-wider text-amber-300 shadow-sm backdrop-blur-md"
              >
                ★ Destaque
              </span>
            </div>
          </div>

          <!-- Conteúdo do Card -->
          <div class="p-5">
            <p class="text-xs font-semibold text-indigo-600 dark:text-indigo-400">
              {{ categoryNames.get(dish.categoryId ?? 0) || 'Sem categoria' }}
            </p>
            <h2 class="mt-1 text-lg font-bold text-zinc-900 dark:text-zinc-50">
              {{ dish.name }}
            </h2>
            <p class="mt-2 line-clamp-2 text-xs text-zinc-500 dark:text-zinc-400">
              {{ dish.description || 'Descrição não informada pelo restaurante.' }}
            </p>
          </div>
        </div>

        <!-- Rodapé do Card com Preço e Ação de Detalhes -->
        <div class="border-t border-zinc-100 p-5 pt-3 dark:border-zinc-800 flex items-center justify-between gap-3">
          <div>
            <span class="text-[11px] uppercase tracking-wider text-zinc-400">Preço</span>
            <p class="text-lg font-extrabold text-zinc-900 dark:text-zinc-100">{{ money(dish.price) }}</p>
          </div>
          <el-button
            plain
            type="primary"
            class="!rounded-xl font-semibold"
            @click="openDetails(dish)"
          >
            <el-icon class="mr-1.5"><View /></el-icon>
            Ver Detalhes
          </el-button>
        </div>
      </article>
    </div>

    <!-- Modal de Detalhes do Prato -->
    <el-dialog
      v-model="detailsOpen"
      append-to-body
      align-center
      class="ism-cash-dialog"
      :title="`Ficha Técnica · ${selectedDish?.name || 'Detalhes do Prato'}`"
      width="min(94vw, 600px)"
    >
      <div v-if="selectedDish" class="cash-dialog-form">
        <div class="cash-dialog-body space-y-5">
          <!-- Foto Grande em Destaque -->
          <div class="relative h-56 w-full overflow-hidden rounded-2xl bg-zinc-100 dark:bg-zinc-950">
            <img
              v-if="selectedDish.urlImage"
              :src="selectedDish.urlImage"
              :alt="selectedDish.name"
              class="h-full w-full object-cover"
            />
            <div v-else class="flex h-full w-full items-center justify-center text-zinc-400 dark:text-zinc-600">
              <svg class="h-16 w-16 opacity-40" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="1.3" d="M12 8c-2.21 0-4 1.343-4 3s1.79 3 4 3 4-1.343 4-3-1.79-3-4-3Zm0 0V5m0 9v5m-7-8H2m20 0h-3" />
              </svg>
            </div>
          </div>

          <!-- Informações Principais -->
          <div class="flex items-start justify-between gap-3">
            <div>
              <span class="text-xs font-semibold uppercase tracking-wider text-indigo-600 dark:text-indigo-400">
                {{ categoryNames.get(selectedDish.categoryId ?? 0) || 'Sem categoria' }}
              </span>
              <h2 class="text-xl font-black text-zinc-900 dark:text-zinc-50">{{ selectedDish.name }}</h2>
            </div>
            <div class="text-right">
              <span class="text-xs text-zinc-400">Preço de Venda</span>
              <p class="text-2xl font-black text-zinc-900 dark:text-zinc-50">{{ money(selectedDish.price) }}</p>
            </div>
          </div>

          <!-- Descrição Completa -->
          <div class="rounded-xl bg-zinc-50 p-4 dark:bg-zinc-850">
            <h3 class="text-xs font-bold uppercase tracking-wider text-zinc-400 mb-1">Descrição / Modo de Servir</h3>
            <p class="whitespace-pre-line text-sm text-zinc-700 dark:text-zinc-300">
              {{ selectedDish.description || 'Nenhuma descrição informada.' }}
            </p>
          </div>

          <!-- Ficha Técnica / Ingredientes do Prato -->
          <div class="space-y-2">
            <div class="flex items-center justify-between">
              <h3 class="text-xs font-bold uppercase tracking-wider text-zinc-400">Ficha Técnica & Insumos Utilizados</h3>
              <span v-if="selectedDish.ingredients?.length" class="text-xs text-zinc-500">
                {{ selectedDish.ingredients.length }} ingrediente(s)
              </span>
            </div>

            <div v-if="!selectedDish.ingredients?.length" class="rounded-xl border border-dashed border-zinc-300 p-4 text-center text-xs text-zinc-500 dark:border-zinc-700">
              Nenhum insumo ou ingrediente vinculado na ficha técnica deste prato.
            </div>
            <div v-else class="divide-y divide-zinc-200 rounded-xl border border-zinc-200 bg-white dark:divide-zinc-800 dark:border-zinc-800 dark:bg-zinc-900">
              <div
                v-for="ing in selectedDish.ingredients"
                :key="ing.productId"
                class="flex items-center justify-between p-3 text-sm"
              >
                <div class="flex items-center gap-2">
                  <span class="flex h-7 w-7 items-center justify-center rounded-lg bg-indigo-50 text-indigo-600 dark:bg-indigo-950 dark:text-indigo-400">
                    <el-icon :size="14"><Tickets /></el-icon>
                  </span>
                  <span class="font-medium text-zinc-800 dark:text-zinc-200">
                    {{ products.get(ing.productId)?.name || ing.name || `Produto #${ing.productId}` }}
                  </span>
                </div>
                <div class="text-right font-semibold text-zinc-700 dark:text-zinc-300">
                  {{ ing.quantity }} {{ products.get(ing.productId)?.unit || 'un' }}
                </div>
              </div>
            </div>
          </div>
        </div>

        <div class="cash-dialog-actions">
          <el-button type="primary" class="!rounded-xl" @click="detailsOpen = false">Fechar</el-button>
        </div>
      </div>
    </el-dialog>
  </div>
</template>
