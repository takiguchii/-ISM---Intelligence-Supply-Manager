<script setup lang="ts">
import { useConfirmation } from "~/composables/useConfirmation";
import { computed, onMounted, ref, watch } from 'vue'
import { useAuthStore } from '~/stores/auth'
import AgentMascot2D from '~/components/assistant/AgentMascot2D.vue'
import { menuService } from '~/services/modules/menu/menuService'

const confirmation = useConfirmation();

interface Category {
  id: number
  name: string
  displayOrder?: number
  isActive?: boolean
  createdAtUtc?: string
  updatedAtUtc?: string
}

interface Ingredient {
  productId: number
  quantity: number
}

interface Dish {
  id: number
  name: string
  description?: string
  categoryId?: number
  category?: Category | null
  price: number
  cost: number
  isActive: boolean
  highlight: boolean
  urlImage?: string
  displayOrder?: number
  ingredients?: Ingredient[]
  createdAtUtc?: string
  updatedAtUtc?: string
  iFoodItemId?: string | null
}

interface ApiError {
  message?: string
  errors?: Record<string, string[]>
}

const authStore = useAuthStore()
const { canUse: canUseAssistant, openSpecialistChat } = useAssistantUi()
const consultarCusto = (id: number) => openSpecialistChat("pricing", {
  sourceView: "cardapio",
  subjectEntityType: "Dish",
  subjectEntityId: id,
  subject: `Precificação — prato ${id}`
}, `Qual é o custo e o preço do prato ${id}?`)
const router = useRouter()
const config = useRuntimeConfig()
const canManageMenu = computed(() => ["Admin", "Manager"].includes(authStore.currentUser?.role ?? ""))
const isOperationalUser = computed(() => ["Chef", "Waiter"].includes(authStore.currentUser?.role ?? ""))

const API_BASE =
  config.public?.apiBase ||
  'http://localhost:8080'

const isSidebarOpen = ref(false)

const categories = ref<Category[]>([])
const dishes = ref<Dish[]>([])

const search = ref('')
const selectedCategory = ref<number | null>(null)
const statusFilter = ref<'all' | 'active' | 'inactive'>('all')
const highlightFilter = ref<'all' | 'highlight'>('all')

const showDishModal = ref(false)
const showCategoryModal = ref(false)

const isEditingDish = ref(false)
const isEditingCategory = ref(false)

const editingDishId = ref<number | null>(null)
const editingCategoryId = ref<number | null>(null)

const isSavingDish = ref(false)
const isSavingCategory = ref(false)

const isDeletingDish = ref<number | null>(null)
const isDeletingCategory = ref<number | null>(null)

const errorMessage = ref('')
const successMessage = ref('')

const dishForm = ref({
  name: '',
  description: '',
  categoryId: null as number | null,
  price: 0,
  cost: 0,
  isActive: true,
  highlight: false,
  urlImage: '',
  displayOrder: 0,
  ingredients: [] as Ingredient[]
})

const categoryForm = ref({
  name: '',
  displayOrder: 0,
  isActive: true
})

const newIngredient = ref({
  productId: 0,
  quantity: 0
})

const imagePreview = ref('')
const fileInput = ref<HTMLInputElement | null>(null)
const cameraInput = ref<HTMLInputElement | null>(null)

const handleFileUpload = (e: Event) => {
  const target = e.target as HTMLInputElement
  const file = target.files?.[0]
  if (!file) return

  if (!file.type.startsWith('image/')) {
    errorMessage.value = 'Por favor, selecione um arquivo de imagem válido.'
    return
  }

  // Redimensiona ou converte para base64
  const reader = new FileReader()
  reader.onload = () => {
    const result = reader.result as string
    dishForm.value.urlImage = result
    imagePreview.value = result
  }
  reader.readAsDataURL(file)
}

const triggerFileInput = () => {
  fileInput.value?.click()
}

const triggerCameraInput = () => {
  cameraInput.value?.click()
}

const clearImage = () => {
  dishForm.value.urlImage = ''
  imagePreview.value = ''
  if (fileInput.value) fileInput.value.value = ''
  if (cameraInput.value) cameraInput.value.value = ''
}

const toggleSidebar = () => {
  isSidebarOpen.value = !isSidebarOpen.value
}

const handleLogout = () => {
  authStore.logout()
  router.push('/login')
}

/**
 * Tenta obter o token de diferentes formatos comuns
 * do authStore/localStorage.
 *
 * Caso seu authStore tenha um nome específico para o token,
 * você pode simplificar esta função.
 */
const getToken = (): string | null => {
  const store = authStore as any

  const token =
    store.token ||
    store.accessToken ||
    store.access_token ||
    store.jwt

  if (token) {
    return token
  }

  if (import.meta.client) {
    const possibleKeys = [
      'token',
      'accessToken',
      'access_token',
      'jwt',
      'auth'
    ]

    for (const key of possibleKeys) {
      const value = localStorage.getItem(key)

      if (!value) continue

      try {
        const parsed = JSON.parse(value)

        if (typeof parsed === 'string') {
          return parsed
        }

        if (parsed?.token) {
          return parsed.token
        }

        if (parsed?.accessToken) {
          return parsed.accessToken
        }

        if (parsed?.access_token) {
          return parsed.access_token
        }
      } catch {
        return value
      }
    }
  }

  return null
}

const getHeaders = () => {
  const token = getToken()

  return {
    'Content-Type': 'application/json',
    ...(token
      ? {
        Authorization: `Bearer ${token}`
      }
      : {})
  }
}

const handleApiError = (error: any) => {
  console.error('Erro na API:', error)

  const data = error?.data as ApiError | undefined

  if (data?.message) {
    errorMessage.value = data.message
    return
  }

  if (data?.errors) {
    const messages = Object.values(data.errors).flat()

    if (messages.length) {
      errorMessage.value = messages.join(', ')
      return
    }
  }

  if (error?.statusMessage) {
    errorMessage.value = error.statusMessage
    return
  }

  errorMessage.value = error?.message || 'Não foi possível concluir a operação. Tente novamente.'
}

const normalizeArrayResponse = <T,>(response: any): T[] => {
  if (Array.isArray(response)) {
    return response
  }

  if (Array.isArray(response?.data)) {
    return response.data
  }

  if (Array.isArray(response?.items)) {
    return response.items
  }

  if (Array.isArray(response?.results)) {
    return response.results
  }

  throw new Error('Resposta inválida ao consultar o cardápio.')
}

const getCategoryName = (categoryId?: number) => {
  if (!categoryId) {
    return 'Sem categoria'
  }

  const category = categories.value.find(
    item => item.id === categoryId
  )

  return category?.name || 'Sem categoria'
}

const getDishCategoryId = (dish: Dish) => {
  return dish.categoryId ?? dish.category?.id ?? null
}

const getDishCategoryName = (dish: Dish) => {
  return (
    dish.category?.name ||
    getCategoryName(getDishCategoryId(dish) ?? undefined)
  )
}

const getRestaurantId = (): number | undefined => {
  return authStore.currentUser?.restaurantId ?? undefined
}

/*
   API - CATEGORIES
*/

const fetchCategories = async () => {
  const response = await menuService.getCategories(getRestaurantId())
  categories.value = normalizeArrayResponse<Category>(response)
}

const createCategory = async () => {
  const name = categoryForm.value.name.trim()

  if (!name) {
    errorMessage.value = 'Informe o nome da categoria.'
    return
  }

  isSavingCategory.value = true
  errorMessage.value = ''

  try {
    await menuService.createCategory({
      restaurantId: getRestaurantId() || 1,
      name,
      displayOrder: categoryForm.value.displayOrder,
      isActive: categoryForm.value.isActive
    })

    successMessage.value = 'Categoria criada com sucesso.'

    closeCategoryModal()
    await fetchCategories()

  } catch (error) {
    handleApiError(error)
  } finally {
    isSavingCategory.value = false
  }
}

const updateCategory = async () => {
  if (!editingCategoryId.value) {
    return
  }

  const name = categoryForm.value.name.trim()

  if (!name) {
    errorMessage.value = 'Informe o nome da categoria.'
    return
  }

  isSavingCategory.value = true
  errorMessage.value = ''

  try {
    await menuService.updateCategory(editingCategoryId.value, {
      name,
      displayOrder: categoryForm.value.displayOrder,
      isActive: categoryForm.value.isActive
    })

    successMessage.value = 'Categoria atualizada com sucesso.'

    closeCategoryModal()
    await fetchCategories()

  } catch (error) {
    handleApiError(error)
  } finally {
    isSavingCategory.value = false
  }
}

const deleteCategory = async (category: Category) => {
  const confirmed = await confirmation.ask({ title: 'Excluir categoria', message: 'A categoria será removida do cardápio. Esta ação não pode ser desfeita.', context: category.name, confirmLabel: 'Excluir categoria', tone: 'danger' })

  if (!confirmed) {
    return
  }

  isDeletingCategory.value = category.id
  errorMessage.value = ''

  try {
    await menuService.deleteCategory(category.id)

    if (selectedCategory.value === category.id) {
      selectedCategory.value = null
    }

    successMessage.value = 'Categoria excluída com sucesso.'

    if (!isOperationalUser.value) {
      await Promise.all([fetchCategories(), fetchDishes()])
    }

  } catch (error) {
    handleApiError(error)
  } finally {
    isDeletingCategory.value = null
  }
}

/*
   API - DISHES
*/

const fetchDishes = async () => {
  const response = await menuService.getDishes(getRestaurantId())
  dishes.value = normalizeArrayResponse<Dish>(response)
}

const createDish = async () => {
  if (!dishForm.value.name.trim()) {
    errorMessage.value = 'Informe o nome do prato.'
    return
  }

  if (!dishForm.value.categoryId) {
    errorMessage.value = 'Selecione uma categoria.'
    return
  }

  if (dishForm.value.price <= 0) {
    errorMessage.value = 'Informe um preço de venda válido.'
    return
  }

  isSavingDish.value = true
  errorMessage.value = ''

  try {
    await menuService.createDish({
      restaurantId: getRestaurantId() || 1,
      name: dishForm.value.name.trim(),
      description: dishForm.value.description.trim() || undefined,
      categoryId: dishForm.value.categoryId,
      price: Number(dishForm.value.price),
      cost: Number(dishForm.value.cost),
      isActive: dishForm.value.isActive,
      highlight: dishForm.value.highlight,
      urlImage: dishForm.value.urlImage.trim() || undefined,
      displayOrder: Number(dishForm.value.displayOrder),
      ingredients: dishForm.value.ingredients.map(ingredient => ({
        productId: Number(ingredient.productId),
        quantity: Number(ingredient.quantity)
      }))
    })

    successMessage.value =
      'Prato criado com sucesso.'

    closeDishModal()
    await fetchDishes()

  } catch (error) {
    handleApiError(error)
  } finally {
    isSavingDish.value = false
  }
}

const updateDish = async () => {
  if (!editingDishId.value) {
    return
  }

  if (!dishForm.value.name.trim()) {
    errorMessage.value = 'Informe o nome do prato.'
    return
  }

  if (!dishForm.value.categoryId) {
    errorMessage.value = 'Selecione uma categoria.'
    return
  }

  if (dishForm.value.price <= 0) {
    errorMessage.value = 'Informe um preço de venda válido.'
    return
  }

  isSavingDish.value = true
  errorMessage.value = ''

  try {
    await menuService.updateDish(editingDishId.value, {
      name: dishForm.value.name.trim(),
      description: dishForm.value.description.trim() || undefined,
      categoryId: dishForm.value.categoryId,
      price: Number(dishForm.value.price),
      cost: Number(dishForm.value.cost),
      isActive: dishForm.value.isActive,
      highlight: dishForm.value.highlight,
      urlImage: dishForm.value.urlImage.trim() || undefined,
      displayOrder: Number(dishForm.value.displayOrder),
      ingredients: dishForm.value.ingredients.map(ingredient => ({
        productId: Number(ingredient.productId),
        quantity: Number(ingredient.quantity)
      }))
    })

    successMessage.value =
      'Prato atualizado com sucesso.'

    closeDishModal()
    await fetchDishes()

  } catch (error) {
    handleApiError(error)
  } finally {
    isSavingDish.value = false
  }
}

const deleteDish = async (dish: Dish) => {
  const confirmed = await confirmation.ask({ title: 'Excluir prato', message: 'O prato será removido do cardápio. Esta ação não pode ser desfeita.', context: dish.name, confirmLabel: 'Excluir prato', tone: 'danger' })

  if (!confirmed) {
    return
  }

  isDeletingDish.value = dish.id
  errorMessage.value = ''

  try {
    await menuService.deleteDish(dish.id)

    successMessage.value =
      'Prato excluído com sucesso.'

    await fetchDishes()

  } catch (error) {
    handleApiError(error)
  } finally {
    isDeletingDish.value = null
  }
}

/*
   MODALS
*/

const resetDishForm = () => {
  dishForm.value = {
    name: '',
    description: '',
    categoryId: selectedCategory.value,
    price: 0,
    cost: 0,
    isActive: true,
    highlight: false,
    urlImage: '',
    displayOrder: 0,
    ingredients: []
  }

  imagePreview.value = ''

  newIngredient.value = {
    productId: 0,
    quantity: 0
  }

  editingDishId.value = null
  isEditingDish.value = false
}

const openCreateDishModal = () => {
  errorMessage.value = ''
  resetDishForm()
  showDishModal.value = true
}

const openEditDishModal = (dish: Dish) => {
  errorMessage.value = ''

  editingDishId.value = dish.id
  isEditingDish.value = true

  dishForm.value = {
    name: dish.name || '',
    description: dish.description || '',
    categoryId: getDishCategoryId(dish),
    price: Number(dish.price || 0),
    cost: Number(dish.cost || 0),
    isActive: dish.isActive ?? true,
    highlight: dish.highlight ?? false,
    urlImage: dish.urlImage || '',
    displayOrder: Number(
      dish.displayOrder || 0
    ),
    ingredients: (dish.ingredients || []).map(
      ingredient => ({
        productId: Number(
          ingredient.productId
        ),
        quantity: Number(
          ingredient.quantity
        )
      })
    )
  }

  imagePreview.value = dish.urlImage || ''

  showDishModal.value = true
}

const closeDishModal = () => {
  showDishModal.value = false
  resetDishForm()
}

const submitDish = async () => {
  if (isEditingDish.value) {
    await updateDish()
    return
  }

  await createDish()
}

const resetCategoryForm = () => {
  categoryForm.value = {
    name: '',
    displayOrder: 0,
    isActive: true
  }

  editingCategoryId.value = null
  isEditingCategory.value = false
}

const openCreateCategoryModal = () => {
  errorMessage.value = ''
  resetCategoryForm()
  showCategoryModal.value = true
}

const openEditCategoryModal = (
  category: Category
) => {
  errorMessage.value = ''

  editingCategoryId.value = category.id
  isEditingCategory.value = true

  categoryForm.value = {
    name: category.name || '',
    displayOrder: Number(
      category.displayOrder || 0
    ),
    isActive: category.isActive ?? true
  }

  showCategoryModal.value = true
}

const closeCategoryModal = () => {
  showCategoryModal.value = false
  resetCategoryForm()
}

const submitCategory = async () => {
  if (isEditingCategory.value) {
    await updateCategory()
    return
  }

  await createCategory()
}

/*
   INGREDIENTS
*/

const addIngredient = () => {
  if (
    newIngredient.value.productId <= 0 ||
    newIngredient.value.quantity <= 0
  ) {
    errorMessage.value =
      'Informe um Product ID e uma quantidade válida.'

    return
  }

  const alreadyExists =
    dishForm.value.ingredients.some(
      ingredient =>
        ingredient.productId ===
        newIngredient.value.productId
    )

  if (alreadyExists) {
    errorMessage.value =
      'Esse produto já foi adicionado aos ingredientes.'

    return
  }

  dishForm.value.ingredients.push({
    productId: Number(
      newIngredient.value.productId
    ),
    quantity: Number(
      newIngredient.value.quantity
    )
  })

  newIngredient.value = {
    productId: 0,
    quantity: 0
  }

  errorMessage.value = ''
}

const removeIngredient = (
  index: number
) => {
  dishForm.value.ingredients.splice(
    index,
    1
  )
}

/*
   FILTERS
*/

const sortBy = ref<"default" | "price-asc" | "price-desc" | "margin-desc" | "name">("default")
const currentPage = ref(1)
const itemsPerPage = ref(6)
const showCategoryManagerModal = ref(false)

const filteredDishes = computed(() => {
  const term = search.value.trim().toLowerCase()

  let result = dishes.value
    .filter(dish => {
      if (selectedCategory.value === null) {
        return true
      }
      return getDishCategoryId(dish) === selectedCategory.value
    })
    .filter(dish => {
      if (!term) {
        return true
      }
      return (
        dish.name?.toLowerCase().includes(term) ||
        dish.description?.toLowerCase().includes(term)
      )
    })
    .filter(dish => {
      if (statusFilter.value === "all") {
        return true
      }
      if (statusFilter.value === "active") {
        return dish.isActive
      }
      return !dish.isActive
    })
    .filter(dish => {
      if (highlightFilter.value === "all") {
        return true
      }
      return dish.highlight
    })

  if (sortBy.value === "price-asc") {
    result = [...result].sort((a, b) => Number(a.price || 0) - Number(b.price || 0))
  } else if (sortBy.value === "price-desc") {
    result = [...result].sort((a, b) => Number(b.price || 0) - Number(a.price || 0))
  } else if (sortBy.value === "margin-desc") {
    result = [...result].sort((a, b) => getMargin(b) - getMargin(a))
  } else if (sortBy.value === "name") {
    result = [...result].sort((a, b) => a.name.localeCompare(b.name))
  }

  return result
})

const totalPages = computed(() => {
  return Math.max(1, Math.ceil(filteredDishes.value.length / itemsPerPage.value))
})

const paginatedDishes = computed(() => {
  const start = (currentPage.value - 1) * itemsPerPage.value
  return filteredDishes.value.slice(start, start + itemsPerPage.value)
})

const paginationStart = computed(() => {
  if (filteredDishes.value.length === 0) return 0
  return (currentPage.value - 1) * itemsPerPage.value + 1
})

const paginationEnd = computed(() => {
  return Math.min(currentPage.value * itemsPerPage.value, filteredDishes.value.length)
})

const goToPage = (page: number) => {
  if (page >= 1 && page <= totalPages.value) {
    currentPage.value = page
  }
}

watch([search, selectedCategory, statusFilter, highlightFilter, sortBy, itemsPerPage], () => {
  currentPage.value = 1
})

const categoryCounts = computed(() => {
  const map = new Map<number, number>()
  for (const d of dishes.value) {
    const catId = getDishCategoryId(d)
    if (catId) {
      map.set(catId, (map.get(catId) || 0) + 1)
    }
  }
  return map
})

const averagePrice = computed(() => {
  if (!dishes.value.length) return 0
  const total = dishes.value.reduce((sum, d) => sum + Number(d.price || 0), 0)
  return total / dishes.value.length
})

const averageMargin = computed(() => {
  if (!averagePrice.value) return 0
  return Math.max(0, ((averagePrice.value - averageCost.value) / averagePrice.value) * 100)
})

const averageCmv = computed(() => {
  if (!averagePrice.value) return 0
  return Math.min(100, (averageCost.value / averagePrice.value) * 100)
})

const getFallbackImage = (categoryName?: string) => {
  const norm = (categoryName || "").toLowerCase()
  if (norm.includes("bebida") || norm.includes("cafeteria")) return "/images/waiter/dish-bebida.svg"
  if (norm.includes("entrada") || norm.includes("petisco")) return "/images/waiter/dish-entrada.svg"
  if (norm.includes("sobremesa") || norm.includes("doce")) return "/images/waiter/dish-sobremesa.svg"
  return "/images/waiter/dish-principal.svg"
}

const onDishImgError = (event: Event, dish: Dish) => {
  const img = event.target as HTMLImageElement
  if (img) {
    img.src = getFallbackImage(getDishCategoryName(dish))
  }
}

const consultarCustoPrato = (dish: Dish) => {
  openSpecialistChat("pricing", {
    sourceView: "cardapio",
    subjectEntityType: "Dish",
    subjectEntityId: dish.id,
    subject: `Precificação — ${dish.name}`
  }, `Qual é o custo atual, margem de contribuição e sugestão de precificação para o prato ${dish.name} (Preço: ${formatCurrency(dish.price)}, Custo: ${formatCurrency(dish.cost)})?`)
}

const consultarEstoquePrato = (dish: Dish) => {
  openSpecialistChat("stock", {
    sourceView: "cardapio",
    subjectEntityType: "Dish",
    subjectEntityId: dish.id,
    subject: `Estoque de Insumos — ${dish.name}`
  }, `Verifique a disponibilidade dos insumos da ficha técnica do prato ${dish.name} no estoque atual.`)
}

const acaoAgentePrecificacao = () => {
  openSpecialistChat("pricing", {
    sourceView: "cardapio",
    subject: "Engenharia de Cardápio & Margens"
  }, "Faça uma análise de engenharia de cardápio e precificação dos pratos ativos, destacando quais itens possuem margem de lucro comprimida e recomendando ajustes.")
}

const acaoAgenteEstoque = () => {
  openSpecialistChat("stock", {
    sourceView: "cardapio",
    subject: "Disponibilidade de Insumos do Cardápio"
  }, "Verifique a disponibilidade dos principais insumos dos pratos do cardápio e aponte se há risco de falta de estoque para atender a demanda.")
}

const acaoAgenteFinanceiro = () => {
  openSpecialistChat("finance", {
    sourceView: "cardapio",
    subject: "Análise Financeira e CMV do Cardápio"
  }, "Apresente uma estimativa do CMV médio geral e do impacto financeiro do mix de produtos do cardápio no resultado operacional.")
}

const openCategoryManagerModal = () => {
  showCategoryManagerModal.value = true
}

const closeCategoryManagerModal = () => {
  showCategoryManagerModal.value = false
}

const totalDishes = computed(
  () => dishes.value.length
)

const activeDishes = computed(
  () =>
    dishes.value.filter(
      dish => dish.isActive
    ).length
)

const highlightedDishes = computed(
  () =>
    dishes.value.filter(
      dish => dish.highlight
    ).length
)

const averageCost = computed(() => {
  if (!dishes.value.length) {
    return 0
  }

  const total = dishes.value.reduce(
    (sum, dish) =>
      sum + Number(dish.cost || 0),
    0
  )

  return total / dishes.value.length
})

const getMargin = (dish: Dish) => {
  const price = Number(dish.price || 0)
  const cost = Number(dish.cost || 0)

  if (!price) {
    return 0
  }

  return ((price - cost) / price) * 100
}

const formatCurrency = (
  value: number
) => {
  return new Intl.NumberFormat(
    'pt-BR',
    {
      style: 'currency',
      currency: 'BRL'
    }
  ).format(Number(value || 0))
}

const formatMargin = (
  dish: Dish
) => {
  return `${getMargin(dish).toFixed(1)}%`
}

const getMarginClass = (
  dish: Dish
) => {
  const margin = getMargin(dish)

  if (margin >= 60) {
    return 'text-emerald-400'
  }

  if (margin >= 30) {
    return 'text-amber-400'
  }

  return 'text-red-400'
}

const handleCategoryChange = async (
  categoryId: number | null
) => {
  selectedCategory.value =
    categoryId

  try {
    await fetchDishes()
  } catch (error) {
    handleApiError(error)
  }
}

const clearFilters = async () => {
  search.value = ''
  selectedCategory.value = null
  statusFilter.value = 'all'
  highlightFilter.value = 'all'

  try {
    await fetchDishes()
  } catch (error) {
    handleApiError(error)
  }
}

/*
   LOAD
*/

const loadPage = async () => {

  errorMessage.value = ''
  successMessage.value = ''

  try {
    authStore.initFromStorage()

    if (!authStore.isAuthenticated) {
      await router.push('/login')
      return
    }

    await Promise.all([
      fetchCategories(),
      fetchDishes()
    ])

  } catch (error) {
    handleApiError(error)
  }
}

onMounted(loadPage)

const canViewFinancials = computed(() => {
  const role = authStore.currentUser?.role ?? ""
  return ["Admin", "Manager", "SuperAdmin"].includes(role)
})

const selectedDishDetails = ref<Dish | null>(null)
const showDetailsModal = ref(false)

const openDishDetails = (dish: Dish) => {
  selectedDishDetails.value = dish
  showDetailsModal.value = true
}

const closeDishDetails = () => {
  showDetailsModal.value = false
  selectedDishDetails.value = null
}

</script>

<template>
  <ConfirmationDialog :state="confirmation.state" @confirm="confirmation.accept" @cancel="confirmation.cancel" />
  <main v-if="isOperationalUser" class="min-h-[calc(100vh-8rem)] flex items-center justify-center px-6">
    <section class="max-w-xl w-full rounded-2xl border border-zinc-200 bg-white p-8 text-center shadow-sm dark:border-zinc-800 dark:bg-zinc-900">
      <p class="text-xs font-semibold uppercase tracking-[0.2em] text-indigo-600 dark:text-indigo-400">Cardápio operacional</p>
      <h1 class="mt-3 text-3xl font-bold text-zinc-900 dark:text-white">Cardápio</h1>
      <p class="mt-3 text-sm text-zinc-600 dark:text-zinc-400">Em construção</p>
    </section>
  </main>
  <div v-else class="light-page max-w-7xl w-full mx-auto px-4 sm:px-6 py-8">

    <!-- MAIN -->
    <main class="flex-1 space-y-6">
      <!-- PAGE HEADER -->
      <section class="p-6 sm:p-8 rounded-2xl bg-gradient-to-r from-zinc-900 via-zinc-900/90 to-zinc-950 border border-zinc-800 shadow-xl">
        <div class="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-5">
          <div class="flex items-center gap-4">
            <div class="w-12 h-12 rounded-2xl bg-gradient-to-br from-emerald-500/20 to-teal-500/10 border border-emerald-500/30 flex items-center justify-center text-emerald-400 shadow-inner">
              <svg class="w-6 h-6" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 6.253v13m0-13C10.832 5.477 9.246 5 7.5 5S4.168 5.477 3 6.253v13C4.168 18.477 5.754 18 7.5 18s3.332.477 4.5 1.253m0-13C13.168 5.477 14.754 5 16.5 5c1.747 0 3.332.477 4.5 1.253v13C19.832 18.477 18.247 18 16.5 18c-1.746 0-3.332.477-4.5 1.253" />
              </svg>
            </div>
            <div>
              <div class="flex items-center gap-2">
                <h1 class="text-2xl sm:text-3xl font-extrabold text-white tracking-tight">
                  Cardápio Inteligente
                </h1>
                <span class="px-2.5 py-0.5 rounded-full text-xs font-semibold bg-emerald-500/10 text-emerald-400 border border-emerald-500/20">
                  {{ activeDishes }} ativos
                </span>
              </div>
              <p class="text-zinc-400 text-xs sm:text-sm mt-1">
                Gestão completa de pratos, fichas técnicas, categorias e suporte dos agentes especialistas de IA.
              </p>
            </div>
          </div>

          <div v-if="canManageMenu" class="flex flex-wrap items-center gap-3">
            <button type="button" @click="openCategoryManagerModal"
              class="px-3.5 py-2 rounded-xl border border-zinc-700 bg-zinc-800/80 hover:bg-zinc-700 text-zinc-300 hover:text-white text-xs sm:text-sm font-medium transition flex items-center gap-2">
              <svg class="w-4 h-4 text-zinc-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 6h16M4 12h16M4 18h7" />
              </svg>
              Categorias
            </button>

            <button type="button" @click="openCreateDishModal"
              class="px-4 py-2 rounded-xl bg-emerald-500 hover:bg-emerald-400 text-zinc-950 text-xs sm:text-sm font-bold shadow-lg shadow-emerald-500/20 transition flex items-center gap-2">
              <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 4v16m8-8H4" />
              </svg>
              Novo Prato
            </button>
          </div>
        </div>
      </section>

      <!-- ALERTS -->
      <div v-if="errorMessage"
        class="p-4 rounded-xl border border-red-900/60 bg-red-950/40 text-red-300 text-sm flex items-start justify-between gap-4">
        <span>{{ errorMessage }}</span>
        <button type="button" @click="errorMessage = ''" class="text-red-400 hover:text-red-200">×</button>
      </div>

      <div v-if="successMessage"
        class="p-4 rounded-xl border border-emerald-900/60 bg-emerald-950/40 text-emerald-300 text-sm flex items-start justify-between gap-4">
        <span>{{ successMessage }}</span>
        <button type="button" @click="successMessage = ''" class="text-emerald-400 hover:text-emerald-200">×</button>
      </div>

      <!-- ANALYTICAL WIDGETS (APENAS PARA ADMINISTRADORES E GERENTES) -->
      <section v-if="canViewFinancials" class="grid grid-cols-1 lg:grid-cols-3 gap-4">
        <!-- WIDGET 1: VISÃO GERAL -->
        <div class="rounded-2xl border border-zinc-800 bg-zinc-900/70 p-5 flex flex-col justify-between">
          <div class="flex items-center justify-between">
            <span class="text-xs font-semibold text-zinc-400 uppercase tracking-wider">Mix de Produtos</span>
            <span class="px-2 py-0.5 rounded-full text-[10px] font-bold bg-zinc-800 text-zinc-300 border border-zinc-700">
              {{ categories.length }} Categorias
            </span>
          </div>

          <div class="my-4 flex items-baseline gap-3">
            <span class="text-3xl font-black text-white">{{ totalDishes }}</span>
            <span class="text-xs text-zinc-400">pratos cadastrados</span>
          </div>

          <div>
            <div class="flex items-center justify-between text-xs text-zinc-400 mb-1.5">
              <span>Disponibilidade ativa</span>
              <span class="font-bold text-emerald-400">{{ totalDishes ? Math.round((activeDishes / totalDishes) * 100) : 0 }}%</span>
            </div>
            <div class="w-full h-2 rounded-full bg-zinc-800 overflow-hidden">
              <div class="h-full bg-gradient-to-r from-emerald-500 to-teal-400 rounded-full transition-all duration-500"
                :style="{ width: `${totalDishes ? (activeDishes / totalDishes) * 100 : 0}%` }" />
            </div>
            <div class="flex items-center gap-3 mt-3 text-[11px] text-zinc-400">
              <span class="flex items-center gap-1"><span class="w-2 h-2 rounded-full bg-emerald-400"></span>{{ activeDishes }} Ativos</span>
              <span class="flex items-center gap-1"><span class="w-2 h-2 rounded-full bg-amber-400"></span>{{ highlightedDishes }} Destaques</span>
              <span v-if="totalDishes - activeDishes > 0" class="flex items-center gap-1"><span class="w-2 h-2 rounded-full bg-zinc-600"></span>{{ totalDishes - activeDishes }} Pausados</span>
            </div>
          </div>
        </div>

        <!-- WIDGET 2: RENTABILIDADE & CMV -->
        <div class="rounded-2xl border border-zinc-800 bg-zinc-900/70 p-5 flex flex-col justify-between">
          <div class="flex items-center justify-between">
            <span class="text-xs font-semibold text-zinc-400 uppercase tracking-wider">Saúde Financeira</span>
            <span :class="[
              'px-2 py-0.5 rounded-full text-[10px] font-bold border',
              averageMargin >= 60 ? 'bg-emerald-950/60 text-emerald-400 border-emerald-800/60' : 'bg-amber-950/60 text-amber-400 border-amber-800/60'
            ]">
              {{ averageMargin >= 60 ? 'Margem Saudável' : 'Atenção a Custos' }}
            </span>
          </div>

          <div class="my-4 flex items-baseline gap-4">
            <div>
              <span class="text-3xl font-black text-emerald-400">{{ averageMargin.toFixed(1) }}%</span>
              <p class="text-[11px] text-zinc-500 uppercase mt-0.5">Margem Média</p>
            </div>
            <div class="h-8 w-px bg-zinc-800" />
            <div>
              <span class="text-2xl font-bold text-zinc-200">{{ averageCmv.toFixed(1) }}%</span>
              <p class="text-[11px] text-zinc-500 uppercase mt-0.5">CMV Médio</p>
            </div>
          </div>

          <div class="grid grid-cols-2 gap-2 pt-2 border-t border-zinc-800/80 text-xs">
            <div>
              <span class="text-zinc-500 text-[11px]">Custo Médio:</span>
              <p class="font-semibold text-zinc-200">{{ formatCurrency(averageCost) }}</p>
            </div>
            <div>
              <span class="text-zinc-500 text-[11px]">Ticket Médio:</span>
              <p class="font-semibold text-zinc-200">{{ formatCurrency(averagePrice) }}</p>
            </div>
          </div>
        </div>

        <!-- WIDGET 3: CENTRAL DOS AGENTES COM MASCOTES 2D -->
        <div class="rounded-2xl border border-indigo-900/50 bg-gradient-to-br from-indigo-950/40 via-zinc-900/80 to-zinc-950 p-5 flex flex-col justify-between relative overflow-hidden">
          <div class="absolute -right-6 -bottom-6 w-24 h-24 bg-indigo-500/10 rounded-full blur-xl pointer-events-none" />

          <div>
            <div class="flex items-center justify-between">
              <div class="flex items-center gap-2">
                <span class="flex h-2 w-2 rounded-full bg-indigo-400 animate-pulse" />
                <span class="text-xs font-bold text-indigo-300 uppercase tracking-wider">Agentes Especialistas</span>
              </div>
              <span class="text-[10px] text-zinc-400 bg-indigo-950/80 border border-indigo-800/60 px-2 py-0.5 rounded-full">Clique para conversar</span>
            </div>
            <p class="text-xs text-zinc-400 mt-1.5 leading-relaxed">
              Consulte a IA para analisar margens de lucro, estoque crítico de ingredientes ou simular reajustes.
            </p>
          </div>

          <!-- MASCOTES INTERATIVOS 2D -->
          <div class="grid grid-cols-2 gap-3 mt-4" v-if="canUseAssistant">
            <!-- AMARELINHO: PRECIFICAÇÃO -->
            <button type="button" @click="acaoAgentePrecificacao"
              class="flex flex-col items-center justify-center p-3 rounded-xl border border-amber-800/40 bg-zinc-900/90 hover:bg-zinc-800 hover:border-amber-500 text-center transition group shadow-sm"
              title="Conversar com Agente de Precificação">
              <div class="w-12 h-9 flex items-center justify-center group-hover:scale-110 transition-transform">
                <AgentMascot2D agent="pricing" size="sm" :interactive="true" mood="curious" />
              </div>
              <span class="text-xs font-bold text-amber-300 mt-1">Precificação</span>
              <span class="text-[10px] text-zinc-400">Margens & Preços</span>
            </button>

            <!-- VERMELHINHO: ESTOQUE -->
            <button type="button" @click="acaoAgenteEstoque"
              class="flex flex-col items-center justify-center p-3 rounded-xl border border-rose-800/40 bg-zinc-900/90 hover:bg-zinc-800 hover:border-rose-500 text-center transition group shadow-sm"
              title="Conversar com Agente de Estoque">
              <div class="w-12 h-9 flex items-center justify-center group-hover:scale-110 transition-transform">
                <AgentMascot2D agent="stock" size="sm" :interactive="true" mood="curious" />
              </div>
              <span class="text-xs font-bold text-rose-300 mt-1">Estoque</span>
              <span class="text-[10px] text-zinc-400">Insumos Críticos</span>
            </button>
          </div>
          <div v-else class="text-xs text-zinc-500 italic mt-3 text-center">
            Assistente disponível para Administradores e Gerentes.
          </div>
        </div>
      </section>

      <!-- UNIFIED CONTROL PANEL: CATEGORIES + SEARCH + FILTERS -->
      <section class="rounded-2xl border border-zinc-800 bg-zinc-900/70 p-4 sm:p-5 space-y-4">
        <!-- ROW 1: SEARCH & FILTERS -->
        <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3">
          <!-- SEARCH -->
          <div class="relative sm:col-span-2 lg:col-span-2">
            <svg class="absolute left-3.5 top-1/2 -translate-y-1/2 w-4 h-4 text-zinc-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="m21 21-4.35-4.35m2.1-5.4a7.5 7.5 0 1 1-15 0 7.5 7.5 0 0 1 15 0Z" />
            </svg>
            <input v-model="search" type="text" placeholder="Buscar por prato ou ingrediente..."
              class="w-full pl-10 pr-4 py-2.5 rounded-xl bg-zinc-950 border border-zinc-800 text-sm text-white placeholder:text-zinc-500 outline-none focus:border-emerald-500 transition" />
          </div>

          <!-- STATUS -->
          <select v-model="statusFilter"
            class="px-3.5 py-2.5 rounded-xl bg-zinc-950 border border-zinc-800 text-xs sm:text-sm text-zinc-300 outline-none focus:border-emerald-500">
            <option value="all">Todos os status</option>
            <option value="active">Apenas Ativos</option>
            <option value="inactive">Apenas Inativos</option>
          </select>

          <!-- HIGHLIGHT -->
          <select v-model="highlightFilter"
            class="px-3.5 py-2.5 rounded-xl bg-zinc-950 border border-zinc-800 text-xs sm:text-sm text-zinc-300 outline-none focus:border-emerald-500">
            <option value="all">Todos os pratos</option>
            <option value="highlight">Apenas Destaques ★</option>
          </select>

          <!-- SORT -->
          <select v-model="sortBy"
            class="px-3.5 py-2.5 rounded-xl bg-zinc-950 border border-zinc-800 text-xs sm:text-sm text-zinc-300 outline-none focus:border-emerald-500">
            <option value="default">Ordenação padrão</option>
            <option value="price-asc">Menor Preço</option>
            <option value="price-desc">Maior Preço</option>
            <option v-if="canViewFinancials" value="margin-desc">Maior Margem</option>
            <option value="name">Nome (A-Z)</option>
          </select>
        </div>

        <!-- ROW 2: CATEGORIES (FLEX-WRAP, NO HORIZONTAL SCROLLBAR DRAG) -->
        <div class="pt-3 border-t border-zinc-800/80">
          <div class="flex items-center justify-between mb-2.5">
            <span class="text-xs font-bold uppercase tracking-wider text-zinc-400">Categorias</span>
            <div class="flex items-center gap-3">
              <button v-if="selectedCategory !== null || search || statusFilter !== 'all' || highlightFilter !== 'all' || sortBy !== 'default'"
                type="button" @click="clearFilters"
                class="text-xs text-zinc-400 hover:text-white transition">
                Limpar filtros
              </button>
              <button v-if="canManageMenu" type="button" @click="openCategoryManagerModal"
                class="text-xs font-semibold text-emerald-400 hover:text-emerald-300 transition flex items-center gap-1">
                <svg class="w-3.5 h-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M10.325 4.317c.426-1.756 2.924-1.756 3.35 0a1.724 1.724 0 002.573 1.066c1.543-.94 3.31.826 2.37 2.37a1.724 1.724 0 001.065 2.572c1.756.426 1.756 2.924 0 3.35a1.724 1.724 0 00-1.066 2.573c.94 1.543-.826 3.31-2.37 2.37a1.724 1.724 0 00-2.572 1.065c-.426 1.756-2.924 1.756-3.35 0a1.724 1.724 0 00-2.573-1.066c-1.543.94-3.31-.826-2.37-2.37a1.724 1.724 0 00-1.065-2.572c-1.756-.426-1.756-2.924 0-3.35a1.724 1.724 0 001.066-2.573c-.94-1.543.826-3.31 2.37-2.37.996.608 2.296.07 2.572-1.065z" />
                  <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 12a3 3 0 11-6 0 3 3 0 016 0z" />
                </svg>
                Gerenciar
              </button>
            </div>
          </div>

          <!-- WRAPPING CHIPS WITHOUT SCROLLBAR -->
          <div class="flex flex-wrap gap-2">
            <button type="button" @click="handleCategoryChange(null)" :class="[
              'px-3.5 py-1.5 rounded-xl text-xs sm:text-sm font-semibold border transition flex items-center gap-2',
              selectedCategory === null
                ? 'bg-white text-zinc-950 border-white shadow-sm'
                : 'bg-zinc-800/90 text-zinc-300 border-zinc-700/80 hover:bg-zinc-700 hover:text-white'
            ]">
              <span>Todos</span>
              <span :class="[
                'px-1.5 py-0.5 rounded-md text-[10px] font-bold',
                selectedCategory === null ? 'bg-zinc-200 text-zinc-900' : 'bg-zinc-700 text-zinc-300'
              ]">
                {{ totalDishes }}
              </span>
            </button>

            <button v-for="category in categories" :key="category.id"
              type="button" @click="handleCategoryChange(category.id)" :class="[
                'px-3.5 py-1.5 rounded-xl text-xs sm:text-sm font-semibold border transition flex items-center gap-2',
                selectedCategory === category.id
                  ? 'bg-white text-zinc-950 border-white shadow-sm'
                  : 'bg-zinc-800/90 text-zinc-300 border-zinc-700/80 hover:bg-zinc-700 hover:text-white'
              ]">
              <span>{{ category.name }}</span>
              <span :class="[
                'px-1.5 py-0.5 rounded-md text-[10px] font-bold',
                selectedCategory === category.id ? 'bg-zinc-200 text-zinc-900' : 'bg-zinc-700 text-zinc-300'
              ]">
                {{ categoryCounts.get(category.id) || 0 }}
              </span>
            </button>
          </div>
        </div>
      </section>

      <!-- DISHES SECTION WITH PAGINATION -->
      <section>
        <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 mb-5">
          <div>
            <h2 class="text-lg font-bold text-white flex items-center gap-2">
              Pratos do Cardápio
              <span class="text-xs font-normal text-zinc-400">
                (Exibindo {{ paginationStart }}-{{ paginationEnd }} de {{ filteredDishes.length }} pratos)
              </span>
            </h2>
          </div>

          <div class="flex items-center gap-2 text-xs text-zinc-400">
            <span>Itens por página:</span>
            <select v-model="itemsPerPage" class="bg-zinc-900 border border-zinc-800 rounded-lg px-2.5 py-1 text-white font-semibold outline-none focus:border-zinc-700">
              <option :value="6">6 pratos</option>
              <option :value="12">12 pratos</option>
              <option :value="24">24 pratos</option>
            </select>
          </div>
        </div>

        <!-- EMPTY STATE -->
        <div v-if="filteredDishes.length === 0"
          class="rounded-2xl border border-dashed border-zinc-800 bg-zinc-900/40 py-16 text-center">
          <div class="mx-auto w-14 h-14 rounded-2xl bg-zinc-900 border border-zinc-800 flex items-center justify-center mb-4 text-zinc-500">
            <svg class="w-7 h-7" fill="none" stroke="currentColor" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" stroke-width="1.5" d="M12 8c-2.21 0-4 1.343-4 3s1.79 3 4 3 4-1.343 4-3-1.79-3-4-3Zm0 0V5m0 9v5m-7-8H2m20 0h-3" />
            </svg>
          </div>
          <h3 class="text-white font-semibold">Nenhum prato encontrado</h3>
          <p class="text-sm text-zinc-500 mt-1">Tente ajustar os filtros ou pesquisar por outro termo.</p>
          <button type="button" @click="clearFilters"
            class="mt-4 px-4 py-2 rounded-xl bg-zinc-800 border border-zinc-700 text-xs font-semibold text-zinc-200 hover:text-white transition">
            Limpar Filtros
          </button>
        </div>

        <!-- DISH CARDS (6 PER PAGE) -->
        <div v-else class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
          <article v-for="dish in paginatedDishes" :key="dish.id"
            class="group flex flex-col justify-between overflow-hidden rounded-2xl border border-zinc-800/80 bg-zinc-900/70 hover:border-zinc-700 hover:shadow-xl hover:shadow-black/40 transition-all duration-300">
            <!-- IMAGE & BADGES -->
            <div>
              <div class="h-48 bg-zinc-950 relative overflow-hidden">
                <img :src="dish.urlImage || getFallbackImage(getDishCategoryName(dish))" :alt="dish.name"
                  loading="lazy" @error="onDishImgError($event, dish)"
                  class="w-full h-full object-cover group-hover:scale-105 transition-transform duration-500" />

                <!-- GRADIENT OVERLAY -->
                <div class="absolute inset-0 bg-gradient-to-t from-zinc-950/80 via-transparent to-black/30 pointer-events-none" />

                <!-- STATUS BADGES -->
                <div class="absolute top-3 left-3 flex flex-wrap gap-1.5">
                  <span :class="[
                    'px-2.5 py-0.5 rounded-md text-[10px] font-extrabold uppercase tracking-wider backdrop-blur-md border',
                    dish.isActive
                      ? 'bg-emerald-950/80 text-emerald-300 border-emerald-700/60'
                      : 'bg-red-950/80 text-red-300 border-red-700/60'
                  ]">
                    {{ dish.isActive ? 'Ativo' : 'Inativo' }}
                  </span>

                  <span v-if="dish.highlight"
                    class="px-2.5 py-0.5 rounded-md text-[10px] font-extrabold uppercase tracking-wider bg-amber-950/80 text-amber-300 border border-amber-700/60 backdrop-blur-md flex items-center gap-1">
                    ★ Destaque
                  </span>

                  <span v-if="dish.iFoodItemId"
                    class="px-2.5 py-0.5 rounded-md text-[10px] font-extrabold uppercase tracking-wider bg-rose-950/80 text-rose-300 border border-rose-700/60 backdrop-blur-md">
                    iFood
                  </span>
                </div>

                <!-- CATEGORY PILL -->
                <div class="absolute bottom-3 left-3">
                  <span class="px-2.5 py-1 rounded-md text-[11px] font-semibold bg-zinc-900/90 text-zinc-300 border border-zinc-700/80 backdrop-blur-md">
                    {{ getDishCategoryName(dish) }}
                  </span>
                </div>
              </div>

              <!-- CONTENT BODY -->
              <div class="p-5">
                <div class="flex items-start justify-between gap-3 mb-2">
                  <h3 class="text-base sm:text-lg font-bold text-white group-hover:text-emerald-400 transition-colors line-clamp-1">
                    {{ dish.name }}
                  </h3>
                  <span class="shrink-0 text-lg sm:text-xl font-extrabold text-white tracking-tight">
                    {{ formatCurrency(dish.price) }}
                  </span>
                </div>

                <p v-if="dish.description" class="text-xs text-zinc-400 line-clamp-2 min-h-[2rem]">
                  {{ dish.description }}
                </p>
                <div v-else class="min-h-[2rem]" />

                <!-- FINANCIAL STRIP: CUSTO, MARGEM & CMV (SÓ EXIBE SE O USUÁRIO TIVER PERMISSÃO FINANCEIRA) -->
                <div v-if="canViewFinancials" class="grid grid-cols-3 gap-2 mt-4 p-2.5 rounded-xl bg-zinc-950/80 border border-zinc-800">
                  <div class="text-center">
                    <span class="text-[10px] uppercase font-semibold text-zinc-500">Custo</span>
                    <p class="text-xs font-bold text-zinc-200 mt-0.5">{{ formatCurrency(dish.cost) }}</p>
                  </div>
                  <div class="text-center border-x border-zinc-800">
                    <span class="text-[10px] uppercase font-semibold text-zinc-500">Margem</span>
                    <p :class="['text-xs font-black mt-0.5', getMarginClass(dish)]">
                      {{ formatMargin(dish) }}
                    </p>
                  </div>
                  <div class="text-center">
                    <span class="text-[10px] uppercase font-semibold text-zinc-500">CMV</span>
                    <p class="text-xs font-bold text-zinc-300 mt-0.5">
                      {{ (100 - getMargin(dish)).toFixed(1) }}%
                    </p>
                  </div>
                </div>
              </div>
            </div>

            <!-- CARD FOOTER ACTIONS -->
            <div class="px-5 pb-5 pt-0">
              <div class="flex items-center gap-2 pt-3 border-t border-zinc-800/80">
                <!-- DETALHES BUTTON (EXPANDIR PRATO) -->
                <button type="button" @click="openDishDetails(dish)"
                  class="flex-1 py-2 px-3 rounded-xl bg-zinc-800 hover:bg-zinc-700 border border-zinc-700 text-xs font-semibold text-zinc-200 hover:text-white transition flex items-center justify-center gap-1.5"
                  title="Ver detalhes completos da ficha técnica e receita">
                  <svg class="w-3.5 h-3.5 text-zinc-400" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 12a3 3 0 11-6 0 3 3 0 016 0z" />
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M2.458 12C3.732 7.943 7.523 5 12 5c4.478 0 8.268 2.943 9.542 7-1.274 4.057-5.064 7-9.542 7-4.477 0-8.268-2.943-9.542-7z" />
                  </svg>
                  Detalhes
                </button>

                <!-- EDIT & DELETE (MANAGERS ONLY) -->
                <div v-if="canManageMenu" class="flex items-center gap-1.5">
                  <button type="button" @click="openEditDishModal(dish)"
                    class="p-2 rounded-xl bg-zinc-800 hover:bg-zinc-700 border border-zinc-700 text-zinc-300 hover:text-white transition"
                    title="Editar prato">
                    <svg class="w-3.5 h-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                      <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15.232 5.232l3.536 3.536m-2.036-5.036a2.5 2.5 0 113.536 3.536L6.5 21.036H3v-3.572L16.732 3.732z" />
                    </svg>
                  </button>

                  <button type="button" @click="deleteDish(dish)" :disabled="isDeletingDish === dish.id"
                    class="p-2 rounded-xl bg-zinc-950 hover:bg-red-950/60 border border-zinc-800 hover:border-red-800 text-zinc-400 hover:text-red-400 transition disabled:opacity-50"
                    title="Excluir prato">
                    <svg class="w-3.5 h-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                      <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 7l-.867 12.142A2 2 0 0116.138 21H7.862a2 2 0 01-1.995-1.858L5 7m5 4v6m4-6v6m1-10V4a1 1 0 00-1-1h-4a1 1 0 00-1 1v3M4 7h16" />
                    </svg>
                  </button>
                </div>
              </div>
            </div>
          </article>
        </div>

        <!-- PAGINATION CONTROLS -->
        <div v-if="totalPages > 1" class="mt-8 flex flex-col sm:flex-row items-center justify-between gap-4 p-4 rounded-2xl border border-zinc-800 bg-zinc-900/60">
          <div class="text-xs text-zinc-400">
            Página <strong class="text-white">{{ currentPage }}</strong> de <strong class="text-white">{{ totalPages }}</strong>
          </div>

          <div class="flex items-center gap-1.5">
            <button type="button" @click="goToPage(currentPage - 1)" :disabled="currentPage === 1"
              class="px-3 py-1.5 rounded-xl border border-zinc-800 bg-zinc-900 text-xs font-semibold text-zinc-300 hover:bg-zinc-800 hover:text-white disabled:opacity-40 disabled:pointer-events-none transition flex items-center gap-1">
              ← Anterior
            </button>

            <button v-for="page in totalPages" :key="page"
              type="button" @click="goToPage(page)" :class="[
                'w-8 h-8 rounded-xl text-xs font-bold transition',
                currentPage === page
                  ? 'bg-white text-zinc-950 shadow-md'
                  : 'bg-zinc-800/80 text-zinc-400 hover:bg-zinc-700 hover:text-white'
              ]">
              {{ page }}
            </button>

            <button type="button" @click="goToPage(currentPage + 1)" :disabled="currentPage === totalPages"
              class="px-3 py-1.5 rounded-xl border border-zinc-800 bg-zinc-900 text-xs font-semibold text-zinc-300 hover:bg-zinc-800 hover:text-white disabled:opacity-40 disabled:pointer-events-none transition flex items-center gap-1">
              Próxima →
            </button>
          </div>
        </div>
      </section>
    </main>

    <!-- DISH DETAILS MODAL (EXPANSÃO DO PRATO) -->
    <Teleport to="body">
      <div v-if="showDetailsModal && selectedDishDetails" class="fixed inset-0 z-50 flex items-center justify-center p-4">
        <div class="absolute inset-0 bg-black/80 backdrop-blur-sm" @click="closeDishDetails" />

        <div class="relative w-full max-w-2xl max-h-[90vh] overflow-y-auto rounded-2xl border border-zinc-800 bg-zinc-950 shadow-2xl">
          <!-- MODAL HEADER -->
          <div class="relative h-64 overflow-hidden bg-zinc-900">
            <img :src="selectedDishDetails.urlImage || getFallbackImage(getDishCategoryName(selectedDishDetails))"
              :alt="selectedDishDetails.name"
              class="w-full h-full object-cover" />
            <div class="absolute inset-0 bg-gradient-to-t from-zinc-950 via-zinc-950/40 to-transparent" />

            <button type="button" @click="closeDishDetails"
              class="absolute top-4 right-4 w-9 h-9 rounded-xl bg-black/60 hover:bg-black/90 text-white flex items-center justify-center transition border border-white/10">
              ✕
            </button>

            <div class="absolute bottom-4 left-6 right-6">
              <span class="px-2.5 py-1 rounded-md text-xs font-semibold bg-emerald-500/20 text-emerald-300 border border-emerald-500/30">
                {{ getDishCategoryName(selectedDishDetails) }}
              </span>
              <div class="flex items-center justify-between mt-2">
                <h3 class="text-2xl font-black text-white">{{ selectedDishDetails.name }}</h3>
                <span class="text-2xl font-extrabold text-emerald-400">{{ formatCurrency(selectedDishDetails.price) }}</span>
              </div>
            </div>
          </div>

          <!-- MODAL BODY -->
          <div class="p-6 space-y-6">
            <!-- DESCRIPTION -->
            <div>
              <h4 class="text-xs font-bold text-zinc-400 uppercase tracking-wider mb-1.5">Descrição</h4>
              <p class="text-sm text-zinc-300 leading-relaxed">{{ selectedDishDetails.description || 'Sem descrição informada.' }}</p>
            </div>

            <!-- FINANCIAL METRICS (ONLY FOR ADMIN/MANAGER) -->
            <div v-if="canViewFinancials" class="p-4 rounded-xl bg-zinc-900 border border-zinc-800 space-y-3">
              <h4 class="text-xs font-bold text-zinc-400 uppercase tracking-wider">Engenharia Financeira & Margem</h4>
              <div class="grid grid-cols-3 gap-3">
                <div class="p-3 rounded-lg bg-zinc-950 border border-zinc-800/80 text-center">
                  <span class="text-[10px] text-zinc-500 uppercase font-semibold">Custo Total</span>
                  <p class="text-sm font-bold text-white mt-0.5">{{ formatCurrency(selectedDishDetails.cost) }}</p>
                </div>
                <div class="p-3 rounded-lg bg-zinc-950 border border-zinc-800/80 text-center">
                  <span class="text-[10px] text-zinc-500 uppercase font-semibold">Margem Bruta</span>
                  <p :class="['text-sm font-black mt-0.5', getMarginClass(selectedDishDetails)]">
                    {{ formatMargin(selectedDishDetails) }}
                  </p>
                </div>
                <div class="p-3 rounded-lg bg-zinc-950 border border-zinc-800/80 text-center">
                  <span class="text-[10px] text-zinc-500 uppercase font-semibold">CMV do Prato</span>
                  <p class="text-sm font-bold text-zinc-300 mt-0.5">
                    {{ (100 - getMargin(selectedDishDetails)).toFixed(1) }}%
                  </p>
                </div>
              </div>

              <!-- AI ACTIONS FOR THIS DISH -->
              <div v-if="canUseAssistant" class="flex gap-2 pt-2">
                <button type="button" @click="consultarCustoPrato(selectedDishDetails); closeDishDetails();"
                  class="flex-1 py-2 px-3 rounded-xl bg-amber-500/10 hover:bg-amber-500/20 border border-amber-500/30 text-xs font-bold text-amber-300 transition flex items-center justify-center gap-2">
                  <AgentMascot2D agent="pricing" size="xs" :interactive="false" mood="curious" />
                  Simular Preço & Margem
                </button>
                <button type="button" @click="consultarEstoquePrato(selectedDishDetails); closeDishDetails();"
                  class="flex-1 py-2 px-3 rounded-xl bg-rose-500/10 hover:bg-rose-500/20 border border-rose-500/30 text-xs font-bold text-rose-300 transition flex items-center justify-center gap-2">
                  <AgentMascot2D agent="stock" size="xs" :interactive="false" mood="curious" />
                  Checar Estoque dos Insumos
                </button>
              </div>
            </div>

            <!-- MODAL FOOTER -->
            <div class="flex justify-end gap-3 pt-4 border-t border-zinc-800">
              <button type="button" @click="closeDishDetails"
                class="px-5 py-2.5 rounded-xl bg-zinc-800 hover:bg-zinc-700 text-sm font-semibold text-zinc-200 hover:text-white transition">
                Fechar
              </button>
            </div>
          </div>
        </div>
      </div>
    </Teleport>
    <!--
         DISH MODAL
    -->
    <Teleport to="body">
      <div v-if="showDishModal" class="light-menu-modal fixed inset-0 z-50 flex items-center justify-center p-4">
        <div class="absolute inset-0 bg-black/80 backdrop-blur-sm" @click="closeDishModal" />

        <div
          class="relative w-full max-w-3xl max-h-[90vh] overflow-y-auto rounded-2xl border border-zinc-800 bg-zinc-950 shadow-2xl">
          <!-- MODAL HEADER -->
          <div
            class="sticky top-0 z-10 flex items-center justify-between px-6 py-5 border-b border-zinc-800 bg-zinc-950/95 backdrop-blur-xl">
            <div>
              <h2 class="text-xl font-bold text-white">
                {{
                  isEditingDish
                    ? 'Editar prato'
                    : 'Novo prato'
                }}
              </h2>

              <p class="text-xs text-zinc-500 mt-1">
                Configure os dados do prato e
                sua receita.
              </p>
            </div>

            <button type="button" @click="closeDishModal"
              class="w-9 h-9 rounded-xl bg-zinc-900 border border-zinc-800 text-zinc-400 hover:text-white hover:bg-zinc-800">
              ×
            </button>
          </div>

          <!-- FORM -->
          <form @submit.prevent="submitDish" class="p-6 space-y-6">
            <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
              <!-- NAME -->
              <div class="md:col-span-2">
                <label class="block text-xs font-semibold text-zinc-400 mb-2">
                  Nome do prato
                </label>

                <input v-model="dishForm.name" type="text" required placeholder="Ex.: Hambúrguer artesanal"
                  class="w-full px-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-white placeholder:text-zinc-600 outline-none focus:border-zinc-600" />
              </div>

              <!-- DESCRIPTION -->
              <div class="md:col-span-2">
                <label class="block text-xs font-semibold text-zinc-400 mb-2">
                  Descrição
                </label>

                <textarea v-model="dishForm.description" rows="3" placeholder="Descrição do prato..."
                  class="w-full px-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-white placeholder:text-zinc-600 outline-none focus:border-zinc-600 resize-none" />
              </div>

              <!-- CATEGORY -->
              <div>
                <label class="block text-xs font-semibold text-zinc-400 mb-2">
                  Categoria
                </label>

                <select v-model="dishForm.categoryId" required
                  class="w-full px-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-zinc-300 outline-none focus:border-zinc-600">
                  <option :value="null">
                    Selecione
                  </option>

                  <option v-for="category in categories" :key="category.id" :value="category.id">
                    {{ category.name }}
                  </option>
                </select>
              </div>

              <!-- IMAGE: URL + FILE UPLOAD / CAMERA -->
              <div class="md:col-span-2 space-y-3">
                <label class="block text-xs font-semibold text-zinc-400">
                  Foto / Imagem do Prato
                </label>

                <div class="flex flex-col lg:flex-row items-start gap-4">
                  <!-- Componente de Upload com suporte a tema Claro/Escuro -->
                  <div class="flex flex-col sm:flex-row gap-3 items-center">
                    <label class="custum-file-upload" for="dish-file-upload">
                      <div class="icon">
                        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24">
                          <g stroke-width="0" id="SVGRepo_bgCarrier"></g>
                          <g stroke-linejoin="round" stroke-linecap="round" id="SVGRepo_tracerCarrier"></g>
                          <g id="SVGRepo_iconCarrier">
                            <path d="M10 1C9.73478 1 9.48043 1.10536 9.29289 1.29289L3.29289 7.29289C3.10536 7.48043 3 7.73478 3 8V20C3 21.6569 4.34315 23 6 23H7C7.55228 23 8 22.5523 8 22C8 21.4477 7.55228 21 7 21H6C5.44772 21 5 20.5523 5 20V9H10C10.5523 9 11 8.55228 11 8V3H18C18.5523 3 19 3.44772 19 4V9C19 9.55228 19.4477 10 20 10C20.5523 10 21 9.55228 21 9V4C21 2.34315 19.6569 1 18 1H10ZM9 7H6.41421L9 4.41421V7ZM14 15.5C14 14.1193 15.1193 13 16.5 13C17.8807 13 19 14.1193 19 15.5V16V17H20C21.1046 17 22 17.8954 22 19C22 20.1046 21.1046 21 20 21H13C11.8954 21 11 20.1046 11 19C11 17.8954 11.8954 17 13 17H14V16V15.5ZM16.5 11C14.142 11 12.2076 12.8136 12.0156 15.122C10.2825 15.5606 9 17.1305 9 19C9 21.2091 10.7909 23 13 23H20C22.2091 23 24 21.2091 24 19C24 17.1305 22.7175 15.5606 20.9844 15.122C20.7924 12.8136 18.858 11 16.5 11Z" clip-rule="evenodd" fill-rule="evenodd"></path>
                          </g>
                        </svg>
                      </div>
                      <div class="text">
                        <span>Clique para carregar imagem</span>
                      </div>
                      <input
                        id="dish-file-upload"
                        ref="fileInput"
                        type="file"
                        accept="image/*"
                        @change="handleFileUpload"
                      />
                    </label>

                    <!-- Botão para tirar foto na hora (Câmera) -->
                    <button
                      type="button"
                      @click="triggerCameraInput"
                      class="h-[200px] w-28 sm:w-32 flex flex-col items-center justify-center gap-3 rounded-[10px] border-2 border-dashed border-zinc-700 hover:border-zinc-500 bg-zinc-900/60 hover:bg-zinc-800/80 transition-all text-xs font-semibold text-zinc-300 hover:text-white p-3 text-center"
                    >
                      <div class="p-3 rounded-full bg-zinc-800 text-zinc-300">
                        <svg xmlns="http://www.w3.org/2000/svg" class="w-6 h-6" fill="none" viewBox="0 0 24 24" stroke="currentColor">
                          <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M3 9a2 2 0 012-2h.93a2 2 0 001.664-.89l.812-1.22A2 2 0 0110.07 4h3.86a2 2 0 011.664.89l.812 1.22A2 2 0 0018.07 7H19a2 2 0 012 2v9a2 2 0 01-2 2H5a2 2 0 01-2-2V9z" />
                          <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M15 13a3 3 0 11-6 0 3 3 0 016 0z" />
                        </svg>
                      </div>
                      <span>Tirar foto agora</span>
                      <input
                        ref="cameraInput"
                        type="file"
                        accept="image/*"
                        capture="environment"
                        class="hidden"
                        @change="handleFileUpload"
                      />
                    </button>
                  </div>

                  <!-- Campo de URL manual mantido + Preview da Imagem -->
                  <div class="flex-1 w-full space-y-3">
                    <div>
                      <span class="block text-xs font-semibold text-zinc-400 mb-2">
                        Ou informe a URL da imagem
                      </span>
                      <input
                        v-model="dishForm.urlImage"
                        type="text"
                        placeholder="https://..."
                        class="w-full px-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-white placeholder:text-zinc-600 outline-none focus:border-zinc-600"
                        @input="imagePreview = dishForm.urlImage"
                      />
                    </div>

                    <!-- Visualização prévia da imagem carregada/digitada -->
                    <div v-if="dishForm.urlImage || imagePreview" class="relative rounded-xl border border-zinc-800 bg-zinc-900/50 p-3 flex items-center gap-3">
                      <div class="w-16 h-16 rounded-lg bg-zinc-950 overflow-hidden shrink-0 border border-zinc-700 flex items-center justify-center">
                        <img
                          :src="imagePreview || dishForm.urlImage"
                          alt="Prévia do prato"
                          class="w-full h-full object-cover"
                          @error="imagePreview = ''"
                        />
                      </div>
                      <div class="flex-1 min-w-0">
                        <p class="text-xs font-bold text-white truncate">Imagem selecionada</p>
                        <p class="text-[11px] text-zinc-400">Pronta para ser salva com o prato</p>
                      </div>
                      <button
                        type="button"
                        @click="clearImage"
                        class="px-2.5 py-1.5 rounded-lg bg-zinc-800 hover:bg-red-950/60 text-zinc-400 hover:text-red-300 text-xs font-semibold transition"
                      >
                        Remover
                      </button>
                    </div>
                  </div>
                </div>
              </div>

              <!-- PRICE -->
              <div>
                <label class="block text-xs font-semibold text-zinc-400 mb-2">
                  Preço de venda
                </label>

                <div class="relative">
                  <span class="absolute left-4 top-1/2 -translate-y-1/2 text-zinc-600 text-sm">
                    R$
                  </span>

                  <input v-model.number="dishForm.price" type="number" min="0" step="0.01" required
                    class="w-full pl-10 pr-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-white outline-none focus:border-zinc-600" />
                </div>
              </div>

              <!-- COST -->
              <div>
                <label class="block text-xs font-semibold text-zinc-400 mb-2">
                  Custo da receita
                </label>

                <div class="relative">
                  <span class="absolute left-4 top-1/2 -translate-y-1/2 text-zinc-600 text-sm">
                    R$
                  </span>

                  <input v-model.number="dishForm.cost" type="number" min="0" step="0.01"
                    class="w-full pl-10 pr-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-white outline-none focus:border-zinc-600" />
                </div>
              </div>

              <!-- DISPLAY ORDER -->
              <div>
                <label class="block text-xs font-semibold text-zinc-400 mb-2">
                  Ordem de exibição
                </label>

                <input v-model.number="dishForm.displayOrder" type="number" min="0"
                  class="w-full px-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-white outline-none focus:border-zinc-600" />
              </div>

              <!-- TOGGLES -->
              <div class="md:col-span-2 grid grid-cols-1 sm:grid-cols-2 gap-3">
                <label
                  class="flex items-center justify-between gap-4 p-4 rounded-xl bg-zinc-900 border border-zinc-800 cursor-pointer">
                  <div>
                    <p class="text-sm font-semibold text-white">
                      Prato ativo
                    </p>

                    <p class="text-xs text-zinc-500 mt-1">
                      Disponível no cardápio.
                    </p>
                  </div>

                  <input v-model="dishForm.isActive" type="checkbox" class="w-5 h-5 accent-white" />
                </label>

                <label
                  class="flex items-center justify-between gap-4 p-4 rounded-xl bg-zinc-900 border border-zinc-800 cursor-pointer">
                  <div>
                    <p class="text-sm font-semibold text-white">
                      Prato destaque
                    </p>

                    <p class="text-xs text-zinc-500 mt-1">
                      Marcar como destaque.
                    </p>
                  </div>

                  <input v-model="dishForm.highlight" type="checkbox" class="w-5 h-5 accent-white" />
                </label>
              </div>
            </div>

            <!-- INGREDIENTS -->
            <div class="rounded-2xl border border-zinc-800 bg-zinc-900/50 p-5">
              <div class="flex items-center justify-between gap-3 mb-4">
                <div>
                  <h3 class="text-sm font-bold text-white">
                    Ingredientes
                  </h3>

                  <p class="text-xs text-zinc-500 mt-1">
                    Informe o Product ID e a
                    quantidade utilizada.
                  </p>
                </div>

                <span class="px-2.5 py-1 rounded-lg bg-zinc-800 border border-zinc-700 text-xs text-zinc-400">
                  {{ dishForm.ingredients.length }}
                </span>
              </div>

              <!-- ADD INGREDIENT -->
              <div class="grid grid-cols-1 sm:grid-cols-[1fr_1fr_auto] gap-2 mb-4">
                <input v-model.number="newIngredient.productId" type="number" min="1" placeholder="Product ID"
                  class="w-full px-3 py-2.5 rounded-xl bg-zinc-950 border border-zinc-800 text-sm text-white placeholder:text-zinc-600 outline-none focus:border-zinc-600" />

                <input v-model.number="newIngredient.quantity" type="number" min="0" step="0.001"
                  placeholder="Quantidade"
                  class="w-full px-3 py-2.5 rounded-xl bg-zinc-950 border border-zinc-800 text-sm text-white placeholder:text-zinc-600 outline-none focus:border-zinc-600" />

                <button type="button" @click="addIngredient"
                  class="px-4 py-2.5 rounded-xl bg-zinc-800 hover:bg-zinc-700 border border-zinc-700 text-sm font-semibold text-zinc-200">
                  Adicionar
                </button>
              </div>

              <!-- INGREDIENT LIST -->
              <div v-if="
                dishForm.ingredients.length
              " class="space-y-2">
                <div v-for="(
ingredient, index
                  ) in dishForm.ingredients" :key="`${ingredient.productId}-${index}`"
                  class="flex items-center justify-between gap-4 px-4 py-3 rounded-xl bg-zinc-950 border border-zinc-800">
                  <div>
                    <p class="text-sm font-semibold text-white">
                      Produto #{{
                        ingredient.productId
                      }}
                    </p>

                    <p class="text-xs text-zinc-500 mt-1">
                      Quantidade:
                      {{
                        ingredient.quantity
                      }}
                    </p>
                  </div>

                  <button type="button" @click="
                    removeIngredient(index)
                    " class="text-xs font-semibold text-zinc-500 hover:text-red-400">
                    Remover
                  </button>
                </div>
              </div>

              <div v-else
                class="py-6 text-center text-xs text-zinc-600 border border-dashed border-zinc-800 rounded-xl">
                Nenhum ingrediente adicionado.
              </div>
            </div>

            <!-- ACTIONS -->
            <div class="flex flex-col-reverse sm:flex-row sm:justify-end gap-3 pt-2">
              <button type="button" @click="closeDishModal"
                class="px-5 py-2.5 rounded-xl bg-zinc-900 hover:bg-zinc-800 border border-zinc-800 text-sm font-semibold text-zinc-300">
                Cancelar
              </button>

              <button type="submit" :disabled="isSavingDish"
                class="px-5 py-2.5 rounded-xl bg-white hover:bg-zinc-200 text-zinc-950 text-sm font-bold disabled:opacity-50 disabled:cursor-not-allowed">
                {{
                  isSavingDish
                    ? 'Salvando...'
                    : isEditingDish
                      ? 'Salvar alterações'
                      : 'Criar prato'
                }}
              </button>
            </div>
          </form>
        </div>
      </div>
    </Teleport>

    <!--
         CATEGORY MODAL
    -->
    <Teleport to="body">
      <div v-if="showCategoryModal" class="light-menu-modal fixed inset-0 z-50 flex items-center justify-center p-4">
        <div class="absolute inset-0 bg-black/80 backdrop-blur-sm" @click="closeCategoryModal" />

        <div class="relative w-full max-w-md rounded-2xl border border-zinc-800 bg-zinc-950 shadow-2xl">
          <div class="flex items-center justify-between px-6 py-5 border-b border-zinc-800">
            <div>
              <h2 class="text-xl font-bold text-white">
                {{
                  isEditingCategory
                    ? 'Editar categoria'
                    : 'Nova categoria'
                }}
              </h2>

              <p class="text-xs text-zinc-500 mt-1">
                Organize os pratos do seu
                cardápio.
              </p>
            </div>

            <button type="button" @click="closeCategoryModal"
              class="w-9 h-9 rounded-xl bg-zinc-900 border border-zinc-800 text-zinc-400 hover:text-white">
              ×
            </button>
          </div>

          <form @submit.prevent="submitCategory" class="p-6 space-y-5">
            <!-- NAME -->
            <div>
              <label class="block text-xs font-semibold text-zinc-400 mb-2">
                Nome
              </label>

              <input v-model="categoryForm.name" type="text" required placeholder="Ex.: Hambúrgueres"
                class="w-full px-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-white placeholder:text-zinc-600 outline-none focus:border-zinc-600" />
            </div>

            <!-- ORDER -->
            <div>
              <label class="block text-xs font-semibold text-zinc-400 mb-2">
                Ordem de exibição
              </label>

              <input v-model.number="categoryForm.displayOrder
                " type="number" min="0"
                class="w-full px-4 py-3 rounded-xl bg-zinc-900 border border-zinc-800 text-sm text-white outline-none focus:border-zinc-600" />
            </div>

            <!-- ACTIVE -->
            <label
              class="flex items-center justify-between gap-4 p-4 rounded-xl bg-zinc-900 border border-zinc-800 cursor-pointer">
              <div>
                <p class="text-sm font-semibold text-white">
                  Categoria ativa
                </p>

                <p class="text-xs text-zinc-500 mt-1">
                  Permitir utilização da
                  categoria.
                </p>
              </div>

              <input v-model="categoryForm.isActive
                " type="checkbox" class="w-5 h-5 accent-white" />
            </label>

            <!-- ACTIONS -->
            <div class="flex flex-col-reverse sm:flex-row sm:justify-end gap-3 pt-2">
              <button type="button" @click="closeCategoryModal"
                class="px-5 py-2.5 rounded-xl bg-zinc-900 hover:bg-zinc-800 border border-zinc-800 text-sm font-semibold text-zinc-300">
                Cancelar
              </button>

              <button type="submit" :disabled="isSavingCategory"
                class="px-5 py-2.5 rounded-xl bg-white hover:bg-zinc-200 text-zinc-950 text-sm font-bold disabled:opacity-50">
                {{
                  isSavingCategory
                    ? 'Salvando...'
                    : isEditingCategory
                      ? 'Salvar alterações'
                      : 'Criar categoria'
                }}
              </button>
            </div>
          </form>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<style scoped>
.custum-file-upload {
  height: 200px;
  width: min(300px, 100%);
  display: flex;
  flex-direction: column;
  gap: 16px;
  cursor: pointer;
  align-items: center;
  justify-content: center;
  border: 2px dashed #3f3f46;
  background-color: #18181b;
  padding: 1.5rem;
  border-radius: 10px;
  box-shadow: 0px 48px 35px -48px rgba(0, 0, 0, 0.4);
  transition: all 0.25s ease;
}

.custum-file-upload:hover {
  border-color: #71717a;
  background-color: #27272a;
}

.custum-file-upload .icon {
  display: flex;
  align-items: center;
  justify-content: center;
}

.custum-file-upload .icon svg {
  height: 64px;
  fill: #a1a1aa;
  transition: fill 0.25s ease;
}

.custum-file-upload:hover .icon svg {
  fill: #f4f4f5;
}

.custum-file-upload .text {
  display: flex;
  align-items: center;
  justify-content: center;
  text-align: center;
}

.custum-file-upload .text span {
  font-weight: 500;
  font-size: 0.825rem;
  color: #a1a1aa;
  transition: color 0.25s ease;
}

.custum-file-upload:hover .text span {
  color: #f4f4f5;
}

.custum-file-upload input {
  display: none;
}

/* Modo claro (Light theme) */
:global(html.light) .custum-file-upload {
  border: 2px dashed #cacaca;
  background-color: rgba(255, 255, 255, 1);
  box-shadow: 0px 48px 35px -48px rgba(0, 0, 0, 0.1);
}

:global(html.light) .custum-file-upload:hover {
  border-color: #9ca3af;
  background-color: #f9fafb;
}

:global(html.light) .custum-file-upload .icon svg {
  fill: rgba(75, 85, 99, 1);
}

:global(html.light) .custum-file-upload:hover .icon svg {
  fill: rgba(17, 24, 39, 1);
}

:global(html.light) .custum-file-upload .text span {
  color: rgba(75, 85, 99, 1);
}

:global(html.light) .custum-file-upload:hover .text span {
  color: rgba(17, 24, 39, 1);
}
</style>
