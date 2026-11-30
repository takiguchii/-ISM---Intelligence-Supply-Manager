<script setup lang="ts">
import CashShiftDetails from '~/components/cash/CashShiftDetails.vue'
import { ElMessage } from 'element-plus'
import { menuService } from '~/services/modules/menu/menuService'
import { cashDate, cashMoney, cashCents, cashOrderTotal, createCashService, CashOrderUnavailableError, CashMovementKind, PaymentMethod, paymentLabels, type LegacyPayment, type Payment, type Receipt, type Shift, type ShiftSummary } from '~/services/modules/cash/cashService'
import { OrderStatus, orderService, type Order } from '~/services/modules/orders/orderService'
import { BackendPaymentMethod, tabService, type OpenTab } from '~/services/modules/orders/tabService'

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()

function cashService() {
  const user = auth.currentUser
  if (!user?.restaurantId) throw new Error('Selecione um restaurante para acessar o caixa.')
  return createCashService(user.restaurantId, user.id)
}

const active = ref<Shift | null>(null)
const historical = ref<Shift | null>(null)
const history = ref<ShiftSummary[]>([])
const page = ref(1)
const legacy = ref<LegacyPayment[]>([])
const legacyPage = ref(1)
const orders = ref<Order[]>([])
const openTabs = ref<OpenTab[]>([])
const search = ref('')
const statusFilter = ref<'all' | 'ready' | 'preparing'>('all')
const queuePage = ref(1)
const pageSize = 9
const tab = ref('queue')
const error = ref('')
const dialogError = ref('')
const busy = ref(false)
const loaded = ref(false)
const openingAmount = ref<number | undefined>(0)
const countedAmount = ref<number>()
const movementAmount = ref<number>()
const movementKind = ref(CashMovementKind.Deposit)
const reason = ref('')
const selected = ref<Order | null>(null)
const selectedTab = ref<OpenTab | null>(null)
const selectedShift = ref<number | null>(null)

// Modal de detalhes
const detailsTab = ref<OpenTab | null>(null)
const detailsDialogOpen = ref(false)

// Modal de edição de itens
const manageTab = ref<OpenTab | null>(null)
const manageOrders = ref<Order[]>([])
const manageDialogOpen = ref(false)
const availableDishes = ref<{ id: number; name: string; price: number }[]>([])
const selectedNewDishId = ref<number | null>(null)
const selectedNewQuantity = ref(1)

// Pagamento
const payments = ref<Payment[]>([])
const retry = ref<{ id: string; payload: string } | null>(null)
const receipt = ref<Receipt | null>(null)
const receiptOpen = ref(false)
const dialog = ref<'payment' | 'movement' | 'close' | null>(null)
const dialogOpen = computed({ get: () => dialog.value !== null, set: value => { if (!value) dialog.value = null } })

const methods = [PaymentMethod.Cash, PaymentMethod.Pix, PaymentMethod.Debit, PaymentMethod.Credit]
const backendPaymentMethod = (method: PaymentMethod) => ({
  [PaymentMethod.Cash]: BackendPaymentMethod.Cash,
  [PaymentMethod.Pix]: BackendPaymentMethod.Pix,
  [PaymentMethod.Debit]: BackendPaymentMethod.DebitCard,
  [PaymentMethod.Credit]: BackendPaymentMethod.CreditCard
}[method])
const orderTotal = cashOrderTotal
const allocated = computed(() => payments.value.reduce((total, payment) => total + cashCents(payment.amount), 0))

// Busca inteligente e normalizada
const normalize = (value: string) => value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim()

function getTabOrders(tabItem: OpenTab | null): Order[] {
  if (!tabItem) return []
  return orders.value.filter(o => tabItem.orderIds.includes(o.id))
}

function isKitchenDone(tabItem: OpenTab | null): boolean {
  if (!tabItem) return true
  const tabOrders = getTabOrders(tabItem)
  if (!tabOrders.length) return true
  return tabOrders.every(o => o.status === OrderStatus.Completed)
}

function getTabItemCount(tabItem: OpenTab): number {
  return getTabOrders(tabItem).reduce((sum, o) => sum + o.items.reduce((acc, it) => acc + it.quantity, 0), 0)
}

function getTabItemsSummary(tabItem: OpenTab): { name: string; quantity: number }[] {
  const map = new Map<string, number>()
  for (const ord of getTabOrders(tabItem)) {
    for (const it of ord.items) {
      map.set(it.dishName, (map.get(it.dishName) ?? 0) + it.quantity)
    }
  }
  return Array.from(map.entries()).map(([name, quantity]) => ({ name, quantity }))
}

const queue = computed(() => {
  const term = normalize(search.value)
  return openTabs.value.filter(item => {
    const kitchenDone = isKitchenDone(item)
    // Filtro por status
    if (statusFilter.value === 'ready' && !kitchenDone) return false
    if (statusFilter.value === 'preparing' && kitchenDone) return false

    if (!term) return true

    // Comparação por nome da mesa / referência (ex: Mesa 01, Mesa 1, Balcão 1)
    const tableRef = normalize(item.tableReference)
    if (tableRef.includes(term)) return true

    // Comparação numérica flexível: "3" casa com "Mesa 03" ou "Mesa 3"
    const termDigits = term.replace(/\D/g, '')
    if (termDigits) {
      const tabDigits = item.tableReference.replace(/\D/g, '')
      if (tabDigits && (parseInt(tabDigits, 10) === parseInt(termDigits, 10) || tabDigits.includes(termDigits))) {
        return true
      }
    }

    // Busca por número de pedido (#8 ou 8)
    const orderIdMatch = item.orderIds.some(id => String(id) === term.replace(/^#/, '') || String(id).includes(term))
    if (orderIdMatch) return true

    // Busca por itens / pratos pedidos na comanda
    const tabOrders = getTabOrders(item)
    for (const ord of tabOrders) {
      for (const it of ord.items) {
        if (normalize(it.dishName).includes(term)) return true
      }
    }

    return false
  })
})

const paginatedQueue = computed(() => {
  const start = (queuePage.value - 1) * pageSize
  return queue.value.slice(start, start + pageSize)
})

const readyCount = computed(() => openTabs.value.filter(t => isKitchenDone(t)).length)
const preparingCount = computed(() => openTabs.value.filter(t => !isKitchenDone(t)).length)
const pendingAmount = computed(() => queue.value.reduce((total, t) => total + cashCents(t.total), 0) / 100)

const dialogTitle = computed(() => ({
  payment: 'Receber Comanda', movement: 'Registrar Movimentação de Caixa', close: 'Fechar Turno de Caixa'
})[dialog.value ?? 'payment'])

function errorMessage(cause: unknown) {
  const data = (cause as { data?: { detail?: string; title?: string } })?.data
  return data?.detail ?? data?.title ?? (cause instanceof Error ? cause.message : 'Não foi possível concluir a operação. Tente novamente.')
}

async function run(action: () => Promise<void>, inDialog = false) {
  if (busy.value) return
  const feedback = inDialog ? dialogError : error
  feedback.value = ''
  busy.value = true
  try { await action() }
  catch (cause) { feedback.value = errorMessage(cause) }
  finally { busy.value = false }
}

async function load() {
  const [current, list, tabs] = await Promise.all([cashService().current(), orderService.list(), tabService.listOpen()])
  active.value = current.shift
  orders.value = list
  openTabs.value = tabs
  loaded.value = true
}

async function loadHistory(nextPage = 1) {
  const result = await cashService().history(nextPage)
  if (result.length || nextPage === 1) {
    page.value = nextPage
    history.value = result
  }
}

async function loadLegacy(nextPage = 1) {
  const list = await orderService.list()
  const result = list.filter(order => order.status === OrderStatus.Paid)
    .slice((nextPage - 1) * 20, nextPage * 20)
    .map(order => ({ orderId: order.id, tableReference: order.tableReference, paidAtUtc: order.paidAtUtc, amount: orderTotal(order) / 100, tabId: order.paidTabId ?? null }))
  if (result.length || nextPage === 1) {
    legacyPage.value = nextPage
    legacy.value = result
  }
}

function openTabDetails(tabItem: OpenTab) {
  detailsTab.value = tabItem
  detailsDialogOpen.value = true
}

function startPayment(tabItem: OpenTab) {
  if (!active.value) return
  selectedTab.value = tabItem
  selected.value = orders.value.find(order => order.id === tabItem.orderIds[0]) ?? null
  selectedShift.value = active.value.shift.id
  payments.value = [{ method: PaymentMethod.Pix, amount: tabItem.total, tendered: null }]
  dialogError.value = ''
  dialog.value = 'payment'
}

function addPayment() {
  const method = methods.find(candidate => !payments.value.some(payment => payment.method === candidate))
  if (method === undefined || !selectedTab.value) return
  payments.value.push({ method, amount: Math.max(0, cashCents(selectedTab.value.total) - allocated.value) / 100, tendered: null })
}

function showReceipt(value: Receipt) {
  receipt.value = value
  receiptOpen.value = true
}

async function confirmPayment() {
  const order = selected.value
  const tabItem = selectedTab.value
  const shift = selectedShift.value
  if (!order || !tabItem || shift === null) return
  const parts = payments.value.map(payment => ({
    method: payment.method, amount: payment.amount,
    tendered: payment.method === PaymentMethod.Cash ? payment.tendered ?? null : null
  }))
  if (parts.length !== 1 || allocated.value !== cashCents(tabItem.total) || parts.some(part => !Number.isFinite(part.amount) || part.amount < 0 || (part.amount === 0 && parts.length > 1) ||
    (part.method === PaymentMethod.Cash && (part.tendered === null || part.tendered < part.amount)))) {
    dialogError.value = 'Confira o total, os valores das parcelas e o dinheiro entregue.'
    return
  }

  const payload = JSON.stringify({ shift, tab: tabItem.id, parts })
  if (retry.value?.payload !== payload) retry.value = { payload, id: crypto.randomUUID() }
  let saved: Receipt
  try {
    const paid = await tabService.pay(tabItem.id, retry.value.id, backendPaymentMethod(parts[0].method), tabItem.total)
    const change = parts[0].method === PaymentMethod.Cash ? Math.max(0, (parts[0].tendered ?? 0) - paid.total) : 0
    saved = await cashService().recordTabPayment(shift, order.id, retry.value.id, [{ ...parts[0], amount: paid.total, change }])
    active.value = (await cashService().current()).shift
  } catch (cause) {
    if (!(cause instanceof CashOrderUnavailableError)) throw cause
    dialog.value = null
    selected.value = null
    selectedTab.value = null
    selectedShift.value = null
    retry.value = null
    error.value = cause.message
    try { await load() }
    catch { error.value += ' Não foi possível atualizar a fila. Use Atualizar para tentar novamente.' }
    return
  }
  retry.value = null
  dialog.value = null
  selectedTab.value = null
  showReceipt(saved)
  try { await load() }
  catch (cause) { error.value = errorMessage(cause) }
}

async function reopenTab(tabId: number) {
  await run(async () => {
    await tabService.reopen(tabId)
    await load()
    tab.value = 'queue'
    ElMessage.success('Comanda reaberta com sucesso! Ela já está disponível na fila.')
  })
}

async function openManageItems(openTab: OpenTab) {
  manageTab.value = openTab
  manageOrders.value = orders.value.filter(o => openTab.orderIds.includes(o.id))
  dialogError.value = ''
  if (!availableDishes.value.length) {
    try {
      const list = await menuService.getDishes()
      availableDishes.value = list.filter(d => d.isActive).map(d => ({ id: d.id, name: d.name, price: d.price }))
    } catch {}
  }
  manageDialogOpen.value = true
}

async function updateOrderItemQuantity(order: Order, itemIndex: number, delta: number) {
  const items = order.items.map((it, idx) => {
    if (idx !== itemIndex) return { dishId: it.dishId, quantity: it.quantity, observation: it.observation }
    return { dishId: it.dishId, quantity: it.quantity + delta, observation: it.observation }
  }).filter(it => it.quantity > 0)

  await run(async () => {
    if (items.length === 0) {
      await orderService.delete(order.id)
    } else {
      await orderService.update({
        tableReference: order.tableReference,
        version: order.version,
        items
      }, order.id)
    }
    await load()
    if (manageTab.value) {
      manageOrders.value = orders.value.filter(o => manageTab.value?.orderIds.includes(o.id))
    }
    if (detailsTab.value) {
      const updated = openTabs.value.find(t => t.id === detailsTab.value?.id)
      if (updated) detailsTab.value = updated
    }
  }, true)
}

async function removeOrderItem(order: Order, itemIndex: number) {
  const items = order.items.filter((_, idx) => idx !== itemIndex)
    .map(it => ({ dishId: it.dishId, quantity: it.quantity, observation: it.observation }))

  await run(async () => {
    if (items.length === 0) {
      await orderService.delete(order.id)
    } else {
      await orderService.update({
        tableReference: order.tableReference,
        version: order.version,
        items
      }, order.id)
    }
    await load()
    if (manageTab.value) {
      manageOrders.value = orders.value.filter(o => manageTab.value?.orderIds.includes(o.id))
    }
    if (detailsTab.value) {
      const updated = openTabs.value.find(t => t.id === detailsTab.value?.id)
      if (updated) detailsTab.value = updated
    }
  }, true)
}

async function addItemToOrder(order: Order) {
  if (!selectedNewDishId.value) return
  const dish = availableDishes.value.find(d => d.id === selectedNewDishId.value)
  if (!dish) return
  const items = order.items.map(it => ({ dishId: it.dishId, quantity: it.quantity, observation: it.observation }))
  const existing = items.find(it => it.dishId === dish.id)
  if (existing) {
    existing.quantity += selectedNewQuantity.value
  } else {
    items.push({ dishId: dish.id, quantity: selectedNewQuantity.value, observation: '' })
  }
  await run(async () => {
    await orderService.update({
      tableReference: order.tableReference,
      version: order.version,
      items
    }, order.id)
    selectedNewDishId.value = null
    selectedNewQuantity.value = 1
    await load()
    if (manageTab.value) {
      manageOrders.value = orders.value.filter(o => manageTab.value?.orderIds.includes(o.id))
    }
    if (detailsTab.value) {
      const updated = openTabs.value.find(t => t.id === detailsTab.value?.id)
      if (updated) detailsTab.value = updated
    }
  }, true)
}

function startShiftAction(action: 'movement' | 'close') {
  dialogError.value = ''
  movementKind.value = CashMovementKind.Deposit
  movementAmount.value = undefined
  countedAmount.value = undefined
  reason.value = ''
  dialog.value = action
}

async function confirmShiftAction() {
  const current = active.value
  if (!current) return
  if (dialog.value === 'movement') {
    if (!movementAmount.value || !reason.value.trim()) {
      dialogError.value = 'Informe o valor e o motivo da movimentação.'
      return
    }
    active.value = await cashService().move(current.shift.id, current.version, movementKind.value, movementAmount.value, reason.value)
  } else {
    if (countedAmount.value === undefined || countedAmount.value === null) {
      dialogError.value = 'Informe o dinheiro contado.'
      return
    }
    historical.value = await cashService().close(current.shift.id, current.version, countedAmount.value)
    active.value = null
    tab.value = 'history'
    openingAmount.value = 0
    dialog.value = null
    try { await loadHistory() }
    catch (cause) { error.value = errorMessage(cause) }
  }
  dialog.value = null
}

async function openShift() {
  if (openingAmount.value === undefined || openingAmount.value === null) {
    error.value = 'Informe o saldo inicial.'
    return
  }
  active.value = await cashService().open(openingAmount.value)
  tab.value = 'queue'
  openFromQuery()
}

function openFromQuery() {
  const order = queue.value.find(item => item.orderIds.includes(Number(route.query.pedido)))
  if (order && active.value && !dialog.value) startPayment(order)
}

onMounted(() => run(async () => {
  if (route.query.tab && typeof route.query.tab === 'string' && ['queue', 'current', 'history', 'legacy'].includes(route.query.tab)) {
    tab.value = route.query.tab
  }
  await load()
  openFromQuery()
}))

watch([search, statusFilter], () => {
  queuePage.value = 1
})

watch(() => route.query.tab, (newTab) => {
  if (newTab && typeof newTab === 'string' && ['queue', 'current', 'history', 'legacy'].includes(newTab)) {
    tab.value = newTab
  }
})

watch(tab, (newVal) => {
  if (route.query.tab !== newVal) {
    void router.replace({ query: { ...route.query, tab: newVal } })
  }
  if (newVal === 'history' && !busy.value) void run(() => loadHistory())
  if (newVal === 'legacy' && !busy.value) void run(() => loadLegacy())
})

watch(() => route.query.pedido, openFromQuery)
</script>

<template>
  <main class="mx-auto w-full max-w-7xl space-y-6 px-4 py-8 text-zinc-900 dark:text-zinc-100 sm:px-6">
    <!-- Top Header -->
    <header class="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
      <div>
        <div class="flex items-center gap-3">
          <h1 class="text-2xl font-bold tracking-tight sm:text-3xl">Operação de Caixa</h1>
          <span v-if="active" class="inline-flex items-center gap-1.5 rounded-full border border-emerald-500/20 bg-emerald-500/10 px-3 py-1 text-xs font-semibold text-emerald-600 dark:text-emerald-400">
            <span class="h-2 w-2 rounded-full bg-emerald-500"></span>
            Turno Aberto #{{ active.shift.id }}
          </span>
          <span v-else-if="loaded" class="inline-flex items-center gap-1.5 rounded-full border border-zinc-300 bg-zinc-100 px-3 py-1 text-xs font-semibold text-zinc-600 dark:border-zinc-700 dark:bg-zinc-800 dark:text-zinc-400">
            <span class="h-2 w-2 rounded-full bg-zinc-400"></span>
            Caixa Fechado
          </span>
        </div>
        <p v-if="active" class="mt-1 text-sm text-zinc-500 dark:text-zinc-400">
          Iniciado em {{ cashDate(active.shift.createdAtUtc) }} · Operador em atividade
        </p>
        <p v-else-if="loaded" class="mt-1 text-sm text-zinc-500 dark:text-zinc-400">
          Abra o turno informando o fundo de caixa para iniciar os recebimentos e baixas do restaurante.
        </p>
      </div>

      <div class="flex flex-wrap items-center gap-2">
        <el-button :loading="busy" class="!rounded-lg" @click="run(load)">
          <el-icon class="mr-1.5"><Refresh /></el-icon>
          Atualizar
        </el-button>
        <template v-if="active">
          <el-button :disabled="busy" class="!rounded-lg" @click="startShiftAction('movement')">
            <el-icon class="mr-1.5"><Money /></el-icon>
            Suprimento / Sangria
          </el-button>
          <el-button :disabled="busy" type="danger" plain class="!rounded-lg" @click="startShiftAction('close')">
            <el-icon class="mr-1.5"><Close /></el-icon>
            Fechar Turno
          </el-button>
        </template>
      </div>
    </header>

    <!-- Feedback Alerts -->
    <el-alert v-if="error" :title="error" type="error" show-icon :closable="false" class="!rounded-xl" />

    <!-- Card de Abertura de Turno (quando fechado) -->
    <section v-if="loaded && !active" class="relative overflow-hidden rounded-2xl border border-emerald-500/30 bg-gradient-to-br from-emerald-500/5 via-teal-500/5 to-transparent p-6 shadow-sm dark:border-emerald-500/20">
      <div class="flex flex-col gap-6 md:flex-row md:items-center md:justify-between">
        <div class="space-y-1">
          <div class="flex items-center gap-2 text-emerald-700 dark:text-emerald-400">
            <el-icon :size="20"><Wallet /></el-icon>
            <h2 class="text-base font-semibold">Iniciar Novo Turno de Caixa</h2>
          </div>
          <p class="text-sm text-zinc-600 dark:text-zinc-400">
            Informe o saldo inicial (fundo de troco) disponível na gaveta para começar a registrar recebimentos.
          </p>
        </div>
        <form class="flex flex-wrap items-center gap-3" @submit.prevent="run(openShift)">
          <div class="flex items-center gap-2 rounded-xl border border-zinc-300 bg-white px-3 py-1.5 shadow-inner dark:border-zinc-700 dark:bg-zinc-900">
            <span class="text-sm font-semibold text-zinc-500">R$</span>
            <el-input-number
              v-model="openingAmount"
              :precision="2"
              :step="0.01"
              :min="0"
              :controls="false"
              placeholder="0,00"
              class="!w-28 text-right font-semibold"
            />
          </div>
          <el-button type="primary" native-type="submit" :loading="busy" class="!rounded-xl !px-5 !py-2.5 font-semibold">
            Abrir Caixa
          </el-button>
        </form>
      </div>
    </section>

    <!-- Abas Principais de Operação -->
    <el-tabs v-model="tab" class="cashier-tabs" stretch>
      <!-- Fila de Recebimento -->
      <el-tab-pane label="Fila de Recebimento" name="queue">
        <section class="space-y-5 pt-2">
          <!-- Barra de Busca e Filtros Rápidos -->
          <div class="flex flex-col gap-3 rounded-2xl border border-zinc-200 bg-white p-4 shadow-sm dark:border-zinc-800 dark:bg-zinc-900/60 lg:flex-row lg:items-center lg:justify-between">
            <div class="relative flex-1 max-w-xl">
              <el-input
                v-model="search"
                clearable
                placeholder="Buscar por mesa (ex: Mesa 3), comanda ou pedido..."
                aria-label="Buscar comanda ou mesa"
                class="search-input !w-full"
              >
                <template #prefix>
                  <el-icon class="text-zinc-400"><Search /></el-icon>
                </template>
              </el-input>
            </div>

            <div class="flex flex-wrap items-center gap-2">
              <span class="text-xs font-medium text-zinc-400 mr-1">Filtrar:</span>
              <button
                type="button"
                :class="[
                  'px-3 py-1.5 rounded-lg text-xs font-semibold transition-all',
                  statusFilter === 'all'
                    ? 'bg-zinc-900 text-white dark:bg-zinc-100 dark:text-zinc-900 shadow-sm'
                    : 'bg-zinc-100 text-zinc-600 hover:bg-zinc-200 dark:bg-zinc-800 dark:text-zinc-300 dark:hover:bg-zinc-700'
                ]"
                @click="statusFilter = 'all'"
              >
                Todas ({{ openTabs.length }})
              </button>
              <button
                type="button"
                :class="[
                  'px-3 py-1.5 rounded-lg text-xs font-semibold transition-all flex items-center gap-1.5',
                  statusFilter === 'ready'
                    ? 'bg-emerald-600 text-white shadow-sm'
                    : 'bg-emerald-500/10 text-emerald-700 hover:bg-emerald-500/20 dark:text-emerald-300 dark:bg-emerald-950/40'
                ]"
                @click="statusFilter = 'ready'"
              >
                <span class="h-1.5 w-1.5 rounded-full bg-emerald-500"></span>
                Prontas ({{ readyCount }})
              </button>
              <button
                type="button"
                :class="[
                  'px-3 py-1.5 rounded-lg text-xs font-semibold transition-all flex items-center gap-1.5',
                  statusFilter === 'preparing'
                    ? 'bg-amber-600 text-white shadow-sm'
                    : 'bg-amber-500/10 text-amber-700 hover:bg-amber-500/20 dark:text-amber-300 dark:bg-amber-950/40'
                ]"
                @click="statusFilter = 'preparing'"
              >
                <span class="h-1.5 w-1.5 rounded-full bg-amber-500"></span>
                Em Preparo ({{ preparingCount }})
              </button>
            </div>
          </div>

          <!-- Totalizador de Comandas -->
          <div v-if="loaded" class="flex flex-wrap items-center justify-between gap-2 px-1 text-xs text-zinc-500 dark:text-zinc-400">
            <p>
              Exibindo <strong class="text-zinc-800 dark:text-zinc-200">{{ queue.length }}</strong> comanda(s) filtrada(s)
            </p>
            <p>
              Total pendente na fila: <strong class="text-zinc-900 dark:text-zinc-100 text-sm font-bold">{{ cashMoney(pendingAmount) }}</strong>
            </p>
          </div>

          <!-- Estado de Carregamento / Vazio -->
          <div v-if="!loaded && busy" class="p-12 text-center text-sm text-zinc-500">
            Carregando comandas e pedidos...
          </div>
          <div v-else-if="loaded && !queue.length" class="flex flex-col items-center justify-center rounded-2xl border border-dashed border-zinc-300 p-12 text-center dark:border-zinc-800">
            <el-icon :size="36" class="text-zinc-400"><Tickets /></el-icon>
            <h3 class="mt-3 text-base font-semibold text-zinc-700 dark:text-zinc-300">Nenhuma comanda encontrada</h3>
            <p class="mt-1 text-sm text-zinc-500">
              {{ search || statusFilter !== 'all' ? 'Tente ajustar os filtros ou a busca digitada.' : 'Não há mesas com pedidos ativos aguardando pagamento no momento.' }}
            </p>
          </div>

          <!-- Grid de Cards de Comandas -->
          <div v-else class="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
            <article
              v-for="tabItem in paginatedQueue"
              :key="tabItem.id"
              class="group relative flex flex-col justify-between overflow-hidden rounded-2xl border border-zinc-200 bg-white p-5 shadow-sm transition-all duration-200 hover:border-emerald-500/40 hover:shadow-md dark:border-zinc-800 dark:bg-zinc-900"
            >
              <div>
                <!-- Top Header do Card: Mesa + Status Badge -->
                <div class="flex items-start justify-between gap-2">
                  <div class="flex items-center gap-2">
                    <span class="flex h-9 w-9 items-center justify-center rounded-xl bg-zinc-100 text-zinc-700 dark:bg-zinc-800 dark:text-zinc-300">
                      <el-icon :size="18"><TakeawayBox /></el-icon>
                    </span>
                    <div>
                      <h2 class="text-base font-bold text-zinc-900 dark:text-zinc-50">
                        {{ tabItem.tableReference }}
                      </h2>
                      <span class="text-xs text-zinc-500 dark:text-zinc-400">Comanda #{{ tabItem.id }}</span>
                    </div>
                  </div>

                  <span
                    v-if="isKitchenDone(tabItem)"
                    class="inline-flex items-center gap-1.5 rounded-full border border-emerald-500/20 bg-emerald-500/10 px-2.5 py-1 text-xs font-semibold text-emerald-600 dark:text-emerald-400"
                  >
                    <span class="h-1.5 w-1.5 rounded-full bg-emerald-500"></span>
                    Pronta
                  </span>
                  <span
                    v-else
                    class="inline-flex items-center gap-1.5 rounded-full border border-amber-500/20 bg-amber-500/10 px-2.5 py-1 text-xs font-semibold text-amber-600 dark:text-amber-400"
                  >
                    <span class="h-1.5 w-1.5 rounded-full bg-amber-500 animate-pulse"></span>
                    Em Preparo
                  </span>
                </div>

                <!-- Valor Total Grande e Legível -->
                <div class="mt-4 rounded-xl bg-zinc-50 p-3.5 dark:bg-zinc-800/50">
                  <span class="text-[11px] font-semibold uppercase tracking-wider text-zinc-500 dark:text-zinc-400">Total a Pagar</span>
                  <p class="text-2xl font-black tracking-tight text-zinc-900 dark:text-zinc-50">
                    {{ cashMoney(tabItem.total) }}
                  </p>
                </div>

                <!-- Resumo dos Itens e Pedidos -->
                <div class="mt-3 space-y-1.5 text-xs text-zinc-600 dark:text-zinc-300">
                  <div class="flex items-center justify-between">
                    <span class="text-zinc-500">Pedidos vinculados:</span>
                    <span class="font-semibold text-zinc-700 dark:text-zinc-200">#{{ tabItem.orderIds.join(', #') }}</span>
                  </div>
                  <div class="flex items-center justify-between">
                    <span class="text-zinc-500">Total de itens:</span>
                    <span class="font-semibold text-zinc-700 dark:text-zinc-200">{{ getTabItemCount(tabItem) }} item(ns)</span>
                  </div>

                  <!-- Resumo rápido dos 2 primeiros pratos -->
                  <div class="pt-2 border-t border-zinc-100 dark:border-zinc-800">
                    <p class="text-[11px] font-medium text-zinc-400 mb-1">Prévia do pedido:</p>
                    <div class="space-y-0.5 truncate text-xs text-zinc-700 dark:text-zinc-300">
                      <div v-for="(it, idx) in getTabItemsSummary(tabItem).slice(0, 2)" :key="idx" class="truncate">
                        • <strong>{{ it.quantity }}x</strong> {{ it.name }}
                      </div>
                      <div v-if="getTabItemsSummary(tabItem).length > 2" class="text-[11px] text-zinc-400">
                        + {{ getTabItemsSummary(tabItem).length - 2 }} outro(s) item(ns)...
                      </div>
                    </div>
                  </div>
                </div>
              </div>

              <!-- Rodapé de Ações -->
              <div class="mt-5 pt-3 border-t border-zinc-100 dark:border-zinc-800 flex flex-col gap-2">
                <div class="grid grid-cols-2 gap-2">
                  <el-button
                    plain
                    size="small"
                    class="!rounded-lg"
                    @click="openTabDetails(tabItem)"
                  >
                    <el-icon class="mr-1"><View /></el-icon>
                    Detalhes
                  </el-button>
                  <el-button
                    plain
                    size="small"
                    class="!rounded-lg"
                    :disabled="busy"
                    @click="openManageItems(tabItem)"
                  >
                    <el-icon class="mr-1"><Edit /></el-icon>
                    Editar itens
                  </el-button>
                </div>

                <el-button
                  type="primary"
                  :disabled="!active || busy"
                  class="!w-full !rounded-xl !py-2.5 font-bold shadow-sm"
                  @click="startPayment(tabItem)"
                >
                  <el-icon class="mr-1.5"><Check /></el-icon>
                  Receber Comanda
                </el-button>
              </div>
            </article>
          </div>

          <!-- Paginação Simples de 9 elementos -->
          <div v-if="queue.length > pageSize" class="flex flex-wrap items-center justify-between gap-3 border-t border-zinc-200 pt-4 dark:border-zinc-800">
            <p class="text-xs text-zinc-500 dark:text-zinc-400">
              Exibindo {{ (queuePage - 1) * pageSize + 1 }} a {{ Math.min(queuePage * pageSize, queue.length) }} de {{ queue.length }} comandas
            </p>
            <el-pagination
              v-model:current-page="queuePage"
              :page-size="pageSize"
              :total="queue.length"
              layout="prev, pager, next"
              background
            />
          </div>
        </section>
      </el-tab-pane>

      <!-- Turno Atual -->
      <el-tab-pane label="Turno Atual" name="current">
        <div class="pt-3">
          <CashShiftDetails v-if="active" :details="active" @receipt="showReceipt" />
          <div v-else class="flex flex-col items-center justify-center rounded-2xl border border-zinc-200 bg-white p-12 text-center dark:border-zinc-800 dark:bg-zinc-900">
            <el-icon :size="40" class="text-zinc-400"><Wallet /></el-icon>
            <h3 class="mt-3 text-base font-semibold">Nenhum turno aberto no momento</h3>
            <p class="mt-1 text-sm text-zinc-500">Abra o turno na aba superior para visualizar o fluxo de caixa atual.</p>
          </div>
        </div>
      </el-tab-pane>

      <!-- Histórico de Turnos -->
      <el-tab-pane label="Histórico de Turnos" name="history">
        <div class="grid gap-5 pt-3 lg:grid-cols-[18rem_1fr]">
          <div class="space-y-3">
            <p v-if="!history.length" class="text-sm text-zinc-500">Nenhum turno encerrado.</p>
            <ul class="space-y-2">
              <li v-for="entry in history" :key="entry.id">
                <button
                  type="button"
                  class="w-full rounded-xl border border-zinc-200 bg-white p-3 text-left transition-all hover:border-emerald-500 dark:border-zinc-800 dark:bg-zinc-900"
                  :class="{ '!border-emerald-500 ring-2 ring-emerald-500/20': historical?.shift.id === entry.id }"
                  :disabled="busy"
                  :aria-pressed="historical?.shift.id === entry.id"
                  @click="run(async () => { historical = await cashService().get(entry.id) })"
                >
                  <span class="block font-semibold">Turno #{{ entry.id }}</span>
                  <span v-if="entry.closedAtUtc" class="text-xs text-zinc-500">{{ cashDate(entry.closedAtUtc) }}</span>
                </button>
              </li>
            </ul>
            <div v-if="history.length" class="flex flex-wrap gap-2 pt-2">
              <el-button size="small" :disabled="busy || page === 1" @click="run(() => loadHistory(page - 1))">Anterior</el-button>
              <el-button size="small" :disabled="busy || history.length < 20" @click="run(() => loadHistory(page + 1))">Próxima</el-button>
            </div>
          </div>
          <section v-if="historical" class="space-y-3">
            <h2 class="font-semibold text-lg">Turno #{{ historical.shift.id }} · Operador #{{ historical.closedByUserId }}</h2>
            <CashShiftDetails :details="historical" @receipt="showReceipt" />
          </section>
        </div>
      </el-tab-pane>

      <!-- Recebimentos Anteriores -->
      <el-tab-pane label="Recebimentos Anteriores" name="legacy">
        <div class="pt-3">
          <p v-if="!legacy.length" class="text-sm text-zinc-500">Nenhum recebimento anterior encontrado.</p>
          <ul v-else class="divide-y divide-zinc-200 dark:divide-zinc-800 rounded-2xl border border-zinc-200 bg-white p-2 dark:border-zinc-800 dark:bg-zinc-900">
            <li v-for="entry in legacy" :key="entry.orderId" class="flex flex-wrap items-center justify-between gap-3 p-4">
              <div>
                <p class="font-medium text-zinc-900 dark:text-zinc-100">
                  Pedido #{{ entry.orderId }} · Comanda {{ entry.tableReference }}
                </p>
                <p class="text-xs text-zinc-500">
                  <span v-if="entry.paidAtUtc">{{ cashDate(entry.paidAtUtc) }}</span>
                </p>
              </div>
              <div class="flex items-center gap-4">
                <p class="text-base font-bold text-zinc-900 dark:text-zinc-50">{{ cashMoney(entry.amount) }}</p>
                <el-button v-if="entry.tabId" size="small" type="warning" plain :disabled="busy" class="!rounded-lg" @click="reopenTab(entry.tabId)">
                  <el-icon class="mr-1"><Refresh /></el-icon>
                  Reabrir comanda
                </el-button>
              </div>
            </li>
          </ul>
          <div v-if="legacy.length" class="mt-4 flex gap-2">
            <el-button size="small" :disabled="busy || legacyPage === 1" @click="run(() => loadLegacy(legacyPage - 1))">Anterior</el-button>
            <el-button size="small" :disabled="busy || legacy.length < 20" @click="run(() => loadLegacy(legacyPage + 1))">Próxima</el-button>
          </div>
        </div>
      </el-tab-pane>
    </el-tabs>

    <!-- Modal de Detalhes da Comanda -->
    <el-dialog
      v-model="detailsDialogOpen"
      append-to-body
      align-center
      class="ism-cash-dialog"
      :title="`Detalhes da Comanda · ${detailsTab?.tableReference}`"
      width="min(94vw, 620px)"
    >
      <div v-if="detailsTab" class="cash-dialog-form">
        <div class="cash-dialog-body space-y-4">
          <!-- Cabeçalho do Detalhe -->
          <div class="cash-panel cash-panel-accent flex items-center justify-between">
            <div>
              <h2 class="text-base font-bold">{{ detailsTab.tableReference }}</h2>
              <p class="text-xs text-zinc-500">Comanda #{{ detailsTab.id }} · Pedidos #{{ detailsTab.orderIds.join(', #') }}</p>
            </div>
            <span
              v-if="isKitchenDone(detailsTab)"
              class="inline-flex items-center gap-1.5 rounded-full border border-emerald-500/20 bg-emerald-500/10 px-3 py-1 text-xs font-semibold text-emerald-600 dark:text-emerald-400"
            >
              Pronta para Pagamento
            </span>
            <span
              v-else
              class="inline-flex items-center gap-1.5 rounded-full border border-amber-500/20 bg-amber-500/10 px-3 py-1 text-xs font-semibold text-amber-600 dark:text-amber-400"
            >
              Em preparo na cozinha
            </span>
          </div>

          <!-- Listagem Completa de Itens -->
          <div class="space-y-3">
            <h3 class="text-xs font-bold uppercase tracking-wider text-zinc-400">Itens Consumidos</h3>
            <div class="divide-y divide-zinc-200 rounded-xl border border-zinc-200 bg-white dark:divide-zinc-800 dark:border-zinc-800 dark:bg-zinc-900/50">
              <template v-for="ord in getTabOrders(detailsTab)" :key="ord.id">
                <div v-for="(it, idx) in ord.items" :key="`${ord.id}-${idx}`" class="flex items-start justify-between gap-3 p-3 text-sm">
                  <div class="flex-1">
                    <p class="font-medium text-zinc-900 dark:text-zinc-100">
                      <strong>{{ it.quantity }}x</strong> {{ it.dishName }}
                    </p>
                    <p v-if="it.observation" class="mt-1 text-xs text-amber-600 dark:text-amber-400">
                      Obs: {{ it.observation }}
                    </p>
                  </div>
                  <div class="text-right">
                    <p class="font-semibold tabular-nums text-zinc-900 dark:text-zinc-100">
                      {{ cashMoney(it.unitPrice * it.quantity) }}
                    </p>
                    <p class="text-[11px] text-zinc-400 tabular-nums">{{ cashMoney(it.unitPrice) }} un.</p>
                  </div>
                </div>
              </template>
            </div>
          </div>

          <!-- Totalizador -->
          <div class="cash-panel flex items-center justify-between text-base">
            <span class="font-bold text-zinc-600 dark:text-zinc-300">Total da Comanda:</span>
            <strong class="text-xl font-black text-zinc-900 dark:text-zinc-50">{{ cashMoney(detailsTab.total) }}</strong>
          </div>
        </div>

        <div class="cash-dialog-actions">
          <el-button @click="detailsDialogOpen = false">Fechar</el-button>
          <el-button plain :disabled="busy" @click="detailsDialogOpen = false; openManageItems(detailsTab)">
            <el-icon class="mr-1"><Edit /></el-icon>
            Editar itens
          </el-button>
          <el-button
            type="primary"
            :disabled="!active || busy"
            @click="detailsDialogOpen = false; startPayment(detailsTab)"
          >
            Receber Comanda
          </el-button>
        </div>
      </div>
    </el-dialog>

    <!-- Modal de Pagamento / Movimentação / Fechamento -->
    <el-dialog class="ism-cash-dialog" append-to-body align-center v-if="dialogOpen" v-model="dialogOpen" :title="dialogTitle" :width="dialog === 'payment' ? 'min(94vw, 680px)' : 'min(94vw, 480px)'" :close-on-click-modal="false" :close-on-press-escape="!busy" :show-close="!busy">
      <form class="cash-dialog-form" @submit.prevent="run(dialog === 'payment' ? confirmPayment : confirmShiftAction, true)">
        <div class="cash-dialog-body space-y-4">
          <el-alert v-if="dialogError" :title="dialogError" type="error" show-icon :closable="false" />
          <template v-if="dialog === 'payment' && selected && selectedTab">
            <!-- Aviso se houver itens em preparo -->
            <div v-if="!isKitchenDone(selectedTab)" class="flex items-center gap-2 rounded-xl border border-amber-500/20 bg-amber-500/10 p-3 text-xs text-amber-700 dark:text-amber-300">
              <el-icon><Warning /></el-icon>
              <span>Esta comanda possui itens ainda em preparo na cozinha. Ao confirmar o recebimento, a comanda será finalizada e baixada diretamente no caixa.</span>
            </div>

            <div class="cash-panel cash-panel-accent">
              <h2 class="text-sm font-semibold">Comanda {{ selectedTab.tableReference }} · Pedidos #{{ selectedTab.orderIds.join(', #') }}</h2>
              <ul class="my-3 max-h-32 space-y-2 overflow-auto text-sm">
                <template v-for="order in orders.filter(item => selectedTab?.orderIds.includes(item.id))" :key="order.id">
                  <li v-for="(item, index) in order.items" :key="`${order.id}-${index}`" class="flex justify-between gap-3">
                    <span>{{ item.quantity }}× {{ item.dishName }}</span>
                    <span class="shrink-0 tabular-nums">{{ cashMoney(item.unitPrice * item.quantity) }}</span>
                  </li>
                </template>
              </ul>
              <div class="cash-total"><span>Total da comanda</span><strong>{{ cashMoney(selectedTab.total) }}</strong></div>
            </div>
            <section v-for="(payment, index) in payments" :key="index" class="cash-panel space-y-3"
              :aria-label="`Pagamento ${index + 1}`">
              <div class="flex flex-wrap items-center justify-between gap-2">
                <h3 class="font-semibold">Pagamento {{ index + 1 }}</h3>
                <el-button v-if="payments.length > 1" text type="danger" :disabled="busy" @click="payments.splice(index, 1)">
                  Remover
                </el-button>
              </div>
              <fieldset :disabled="busy" class="grid min-w-0 gap-3 sm:grid-cols-2">
                <label class="cash-field">Forma de pagamento
                  <el-select popper-class="ism-cash-options" v-model="payment.method" :disabled="busy">
                    <el-option v-for="method in methods" :key="method" :label="paymentLabels[method]" :value="method"
                      :disabled="payments.some((part, partIndex) => partIndex !== index && part.method === method)" />
                  </el-select>
                </label>
                <label class="cash-field">Valor do pagamento
                  <el-input-number v-model="payment.amount" :precision="2" :step="0.01" :min="0" :controls="false" :disabled="busy" />
                </label>
                <template v-if="payment.method === PaymentMethod.Cash">
                  <label class="cash-field">Dinheiro entregue
                    <el-input-number v-model="payment.tendered" :precision="2" :step="0.01" :min="0" :controls="false" :disabled="busy" />
                  </label>
                  <div class="cash-result self-end" aria-live="polite">
                    <span>Troco</span>
                    <strong>{{ cashMoney(Math.max(0, (payment.tendered ?? 0) - (payment.amount || 0))) }}</strong>
                  </div>
                </template>
              </fieldset>
            </section>
            <div class="flex flex-wrap items-center justify-between gap-3">
              <el-button :disabled="busy || payments.length === methods.length" @click="addPayment">Dividir pagamento</el-button>
              <p class="cash-result" aria-live="polite">
                <span>{{ allocated > cashCents(selectedTab.total) ? 'Valor excedente' : 'Restante' }}</span>
                <strong>{{ cashMoney(Math.abs(cashCents(selectedTab.total) - (allocated || 0)) / 100) }}</strong>
              </p>
            </div>
          </template>

          <template v-else-if="dialog === 'movement'">
            <label class="cash-field">Tipo de movimentação
              <el-select popper-class="ism-cash-options" v-model="movementKind" :disabled="busy">
                <el-option label="Suprimento (Entrada)" :value="CashMovementKind.Deposit" />
                <el-option label="Sangria (Retirada)" :value="CashMovementKind.Withdrawal" />
              </el-select>
            </label>
            <label class="cash-field">Valor em dinheiro
              <el-input-number v-model="movementAmount" :precision="2" :step="0.01" :min="0" :controls="false" :disabled="busy" />
            </label>
            <label class="cash-field">Motivo
              <el-input v-model="reason" type="textarea" :rows="3" maxlength="250" show-word-limit resize="vertical" :disabled="busy" />
            </label>
          </template>

          <template v-else-if="dialog === 'close' && active">
            <div class="cash-panel cash-panel-accent cash-total"><span>Dinheiro esperado na gaveta</span><strong>{{ cashMoney(active.expectedCash) }}</strong></div>
            <label class="cash-field">Dinheiro contado
              <el-input-number v-model="countedAmount" :precision="2" :step="0.01" :min="0" :controls="false" :disabled="busy" />
            </label>
            <div v-if="countedAmount != null" class="cash-result" aria-live="polite">
              <span>Diferença apurada</span>
              <strong :class="countedAmount - active.expectedCash >= 0 ? 'text-emerald-600' : 'text-red-500'">{{ cashMoney(countedAmount - active.expectedCash) }}</strong>
            </div>
          </template>
        </div>
        <div class="cash-dialog-actions">
          <el-button :disabled="busy" @click="dialog = null">Voltar</el-button>
          <el-button type="primary" native-type="submit" :loading="busy">
            {{ dialog === 'payment' ? 'Confirmar recebimento' : dialog === 'close' ? 'Confirmar fechamento' : 'Registrar' }}
          </el-button>
        </div>
      </form>
    </el-dialog>

    <!-- Modal de Comprovante de Pagamento -->
    <el-dialog class="ism-cash-dialog" append-to-body align-center v-if="receiptOpen" v-model="receiptOpen" title="Comprovante Interno de Recebimento" width="min(94vw, 480px)">
      <div v-if="receipt" class="cash-dialog-form">
        <div class="cash-dialog-body space-y-4">
          <div class="cash-panel cash-panel-accent">
            <h2 class="font-semibold">Pedido #{{ receipt.orderId }} · Recebimento #{{ receipt.id }}</h2>
            <p class="cash-muted mt-1">Turno #{{ receipt.shiftId }} · Operador #{{ receipt.operatorId }}</p>
            <p class="cash-muted">{{ cashDate(receipt.createdAtUtc) }}</p>
          </div>
          <div class="cash-panel">
            <ul class="space-y-3">
              <li v-for="payment in receipt.payments" :key="payment.method">
                <div class="flex justify-between gap-3">
                  <span>{{ paymentLabels[payment.method] }}</span>
                  <strong class="tabular-nums">{{ cashMoney(payment.amount) }}</strong>
                </div>
                <p v-if="payment.tendered !== null" class="cash-muted mt-1 text-xs">
                  Entregue {{ cashMoney(payment.tendered) }} · Troco {{ cashMoney(payment.change) }}
                </p>
              </li>
            </ul>
            <div class="cash-total mt-4 border-t pt-3">
              <span>Total recebido</span>
              <strong>{{ cashMoney(receipt.payments.reduce((sum, part) => sum + part.amount, 0)) }}</strong>
            </div>
          </div>
        </div>
        <div class="cash-dialog-actions">
          <el-button type="primary" @click="receiptOpen = false">Fechar comprovante</el-button>
        </div>
      </div>
    </el-dialog>

    <!-- Modal de Edição de Itens da Comanda -->
    <el-dialog class="ism-cash-dialog" append-to-body align-center v-model="manageDialogOpen" title="Editar Itens da Comanda" width="min(94vw, 640px)" :close-on-click-modal="false" :close-on-press-escape="!busy" :show-close="!busy">
      <div class="cash-dialog-form">
        <div class="cash-dialog-body space-y-4">
          <el-alert v-if="dialogError" :title="dialogError" type="error" show-icon :closable="false" />
          <div v-if="manageTab" class="cash-panel cash-panel-accent">
            <h2 class="font-semibold text-sm">Comanda {{ manageTab.tableReference }}</h2>
            <p class="text-xs text-zinc-500 mt-1">Total atualizado: <strong class="text-zinc-900 dark:text-zinc-100">{{ cashMoney(manageTab.total) }}</strong></p>
          </div>

          <div v-if="!manageOrders.length" class="text-sm text-zinc-500 p-4 text-center">
            Nenhum pedido encontrado nesta comanda.
          </div>

          <div v-for="ord in manageOrders" :key="ord.id" class="cash-panel space-y-3">
            <div class="flex justify-between items-center text-xs font-semibold">
              <span>Pedido #{{ ord.id }}</span>
              <el-tag size="small" :type="ord.status === 3 ? 'success' : 'info'">{{ ord.status === 3 ? 'Entregue' : 'Em preparo' }}</el-tag>
            </div>

            <div v-for="(it, idx) in ord.items" :key="`${ord.id}-${it.dishId}-${idx}`" class="flex items-center justify-between gap-3 text-sm border-b border-zinc-200 dark:border-zinc-700 pb-2">
              <div class="flex-1">
                <p class="font-medium">{{ it.dishName }}</p>
                <p class="text-xs text-zinc-500">{{ cashMoney(it.unitPrice) }} un.<span v-if="it.observation"> · Obs: {{ it.observation }}</span></p>
              </div>
              <div class="flex items-center gap-2">
                <el-button size="small" circle :disabled="busy" @click="updateOrderItemQuantity(ord, idx, -1)">-</el-button>
                <span class="w-6 text-center font-medium">{{ it.quantity }}</span>
                <el-button size="small" circle :disabled="busy" @click="updateOrderItemQuantity(ord, idx, 1)">+</el-button>
                <el-button size="small" type="danger" text :disabled="busy" @click="removeOrderItem(ord, idx)">Excluir</el-button>
              </div>
            </div>

            <div class="pt-2 flex flex-wrap gap-2 items-center">
              <el-select v-model="selectedNewDishId" placeholder="Adicionar prato ou bebida..." size="small" class="flex-1 min-w-[200px]" filterable>
                <el-option v-for="d in availableDishes" :key="d.id" :label="`${d.name} (${cashMoney(d.price)})`" :value="d.id" />
              </el-select>
              <el-input-number v-model="selectedNewQuantity" :min="1" :max="99" size="small" class="w-24" />
              <el-button size="small" type="primary" plain :disabled="busy || !selectedNewDishId" @click="addItemToOrder(ord)">Adicionar</el-button>
            </div>
          </div>
        </div>
        <div class="cash-dialog-actions">
          <el-button type="primary" @click="manageDialogOpen = false">Concluir</el-button>
        </div>
      </div>
    </el-dialog>
  </main>
</template>

<style>
.search-input .el-input__wrapper {
  border-radius: 0.75rem;
  padding: 0.5rem 0.75rem;
  box-shadow: 0 1px 2px 0 rgba(0, 0, 0, 0.05);
}

.cashier-tabs .el-tabs__header {
  margin-bottom: 1.25rem;
}

.cashier-tabs .el-tabs__nav-wrap::after {
  height: 1px;
}

.ism-cash-dialog.el-dialog {
  --cash-ink: var(--el-text-color-primary);
  --cash-muted: var(--el-text-color-secondary);
  --cash-border: var(--el-border-color-light);
  --cash-panel: var(--el-fill-color-extra-light);
  padding: 0;
  border: 1px solid var(--cash-border);
  border-radius: 20px;
  overflow: hidden;
  box-shadow: var(--el-box-shadow-dark);
}

html.dark .ism-cash-dialog,
html.dark .ism-cash-options {
  --el-bg-color: #18181b;
  --el-bg-color-overlay: #18181b;
  --el-text-color-primary: #fafafa;
  --el-text-color-regular: #e4e4e7;
  --el-text-color-secondary: #a1a1aa;
  --el-text-color-placeholder: #a1a1aa;
  --el-border-color: #52525b;
  --el-border-color-light: #3f3f46;
  --el-fill-color-blank: #18181b;
  --el-fill-color-light: #27272a;
  --el-fill-color-extra-light: #202024;
  --el-fill-color: #2c2c31;
  --el-color-primary-light-7: #284977;
  --el-color-primary-light-9: #19273b;
}

.ism-cash-dialog .el-dialog__header {
  margin: 0;
  padding: 18px 54px 16px 22px;
  border-bottom: 1px solid var(--cash-border);
}

.ism-cash-dialog .el-dialog__title {
  font-size: 19px;
  font-weight: 650;
  color: var(--cash-ink);
}

.ism-cash-dialog .el-dialog__headerbtn {
  height: 54px;
}

.ism-cash-dialog .cash-dialog-form {
  display: flex;
  flex-direction: column;
  max-height: calc(90dvh - 70px);
  color: var(--cash-ink);
}

.ism-cash-dialog .cash-dialog-body {
  min-height: 0;
  overflow-y: auto;
  padding: 18px 22px;
}

.ism-cash-dialog .cash-dialog-actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 8px;
  padding: 14px 22px;
  border-top: 1px solid var(--cash-border);
  background: var(--cash-panel);
}

.ism-cash-dialog .cash-dialog-actions .el-button {
  margin: 0;
}

.ism-cash-dialog .cash-panel {
  padding: 14px;
  border: 1px solid var(--cash-border);
  border-radius: 14px;
  background: var(--cash-panel);
}

.ism-cash-dialog .cash-panel-accent {
  background: var(--el-color-primary-light-9);
  border-color: var(--el-color-primary-light-7);
}

.ism-cash-dialog .cash-total,
.ism-cash-dialog .cash-result {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  justify-content: space-between;
  gap: 6px 12px;
  border-color: var(--cash-border);
}

.ism-cash-dialog .cash-total strong {
  font-size: 19px;
  font-variant-numeric: tabular-nums;
}

.ism-cash-dialog .cash-result {
  padding: 7px 10px;
  border-radius: 8px;
  background: var(--el-fill-color);
}

.ism-cash-dialog .cash-field {
  display: grid;
  min-width: 0;
  gap: 5px;
  font-size: 13px;
  font-weight: 550;
}

.ism-cash-dialog .cash-field .el-input-number {
  width: 100%;
}

.ism-cash-dialog .cash-field .el-input-number input {
  text-align: start;
}

.ism-cash-dialog .cash-muted {
  color: var(--cash-muted);
}

@media (max-width: 480px) {
  .ism-cash-dialog .el-dialog__header,
  .ism-cash-dialog .cash-dialog-body,
  .ism-cash-dialog .cash-dialog-actions {
    padding-left: 14px;
  }

  .ism-cash-dialog .cash-dialog-body,
  .ism-cash-dialog .cash-dialog-actions {
    padding-right: 14px;
  }
}
</style>
