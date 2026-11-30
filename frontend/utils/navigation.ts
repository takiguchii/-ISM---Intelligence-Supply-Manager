import type { User } from "~/types/auth";

export type AppRole = "Admin" | "Manager" | "Chef" | "Waiter" | "Cashier";

export type NavigationCategory =
  | "VISÃO GERAL"
  | "GESTÃO OPERACIONAL"
  | "FINANCEIRO"
  | "ADMINISTRAÇÃO"
  | "MOVIMENTAÇÕES"
  | "OPERAÇÃO DE CAIXA";

export type NavigationItem = {
  id: string;
  label: string;
  icon: string;
  route: string;
  roles: readonly AppRole[];
  navigationRoles?: readonly AppRole[];
  category?: NavigationCategory;
  requiresRestaurant?: boolean;
};

const restaurantRoles = ["Admin", "Manager", "Chef", "Waiter"] as const;
const managementRoles = ["Admin", "Manager"] as const;

export const navigationItems: readonly NavigationItem[] = [
  { id: "dashboard", label: "Dashboard", icon: "dashboard", route: "/", roles: ["Admin", "Manager"], category: "VISÃO GERAL" },
  { id: "financeiro", label: "Financeiro", icon: "wallet", route: "/financeiro", roles: managementRoles, category: "FINANCEIRO", requiresRestaurant: true },
  { id: "caixa", label: "Caixa", icon: "wallet", route: "/caixa", roles: ["Cashier"], category: "FINANCEIRO", requiresRestaurant: true },
  { id: "atendimento", label: "Atendimento", icon: "tray", route: "/atendimento", roles: ["Admin", "Manager", "Waiter"], navigationRoles: ["Waiter"], category: "MOVIMENTAÇÕES", requiresRestaurant: true },
  { id: "cozinha", label: "Cozinha", icon: "chef-hat", route: "/cozinha", roles: ["Admin", "Manager", "Chef"], navigationRoles: ["Chef"], category: "MOVIMENTAÇÕES", requiresRestaurant: true },
  { id: "pedidos", label: "Pedidos", icon: "clipboard-list", route: "/pedidos", roles: restaurantRoles, category: "GESTÃO OPERACIONAL", requiresRestaurant: true },
  { id: "cardapio", label: "Cardápio", icon: "menu", route: "/cardapio", roles: restaurantRoles, category: "GESTÃO OPERACIONAL", requiresRestaurant: true },
  { id: "estoque", label: "Estoque", icon: "boxes", route: "/estoque", roles: managementRoles, category: "GESTÃO OPERACIONAL", requiresRestaurant: true },
  { id: "fornecedores", label: "Fornecedores", icon: "truck", route: "/fornecedores", roles: managementRoles, category: "GESTÃO OPERACIONAL", requiresRestaurant: true },
  { id: "funcionarios", label: "Funcionários", icon: "users", route: "/funcionarios", roles: managementRoles, category: "ADMINISTRAÇÃO", requiresRestaurant: true },
  { id: "integracoes", label: "Integrações", icon: "plug", route: "/integracoes", roles: managementRoles, category: "ADMINISTRAÇÃO", requiresRestaurant: true },
  { id: "configuracoes", label: "Configurações", icon: "gear", route: "/configuracoes", roles: managementRoles, category: "ADMINISTRAÇÃO" }
];

const roleHome: Record<AppRole, string> = {
  Admin: "/",
  Manager: "/",
  Chef: "/chef",
  Waiter: "/garcom",
  Cashier: "/caixa"
};

function isAppRole(role: string | undefined): role is AppRole {
  return role === "Admin" || role === "Manager" || role === "Chef" || role === "Waiter" || role === "Cashier";
}

export function homeForUser(user: User | null): string {
  return user && isAppRole(user.role) ? roleHome[user.role] : "/login";
}

export function canAccessRoute(user: User | null, path: string): boolean {
  if (!user || !isAppRole(user.role)) return false;

  if (path === "/chef" || path === "/cozinha") return user.role === "Chef" && !!user.restaurantId;
  if (path === "/garcom" || path === "/atendimento") return user.role === "Waiter" && !!user.restaurantId;
  if (path === "/caixa" || path.startsWith("/caixa")) return user.role === "Cashier" && !!user.restaurantId;
  if (path === "/cardapio") return (user.role === "Admin" || user.role === "Manager" || user.role === "Chef" || user.role === "Waiter" || user.role === "Cashier") && !!user.restaurantId;

  const item = navigationItems.find((candidate) => candidate.route === path);
  if (!item) return true;

  return item.roles.includes(user.role) && (!item.requiresRestaurant || !!user.restaurantId);
}

export function navigationForUser(user: User | null): NavigationItem[] {
  if (!user || !isAppRole(user.role)) return [];
  const role = user.role;

  if (role === "Cashier") {
    return [
      { id: "caixa-queue", label: "Fila de Comandas", icon: "tray", route: "/caixa?tab=queue", roles: ["Cashier"], category: "OPERAÇÃO DE CAIXA", requiresRestaurant: true },
      { id: "caixa-shift", label: "Turno Atual", icon: "wallet", route: "/caixa?tab=current", roles: ["Cashier"], category: "OPERAÇÃO DE CAIXA", requiresRestaurant: true },
      { id: "caixa-history", label: "Histórico de Turnos", icon: "clipboard-list", route: "/caixa?tab=history", roles: ["Cashier"], category: "OPERAÇÃO DE CAIXA", requiresRestaurant: true },
      { id: "caixa-legacy", label: "Recebimentos", icon: "receipt", route: "/caixa?tab=legacy", roles: ["Cashier"], category: "OPERAÇÃO DE CAIXA", requiresRestaurant: true },
      { id: "caixa-cardapio", label: "Consultar Cardápio", icon: "menu", route: "/cardapio", roles: ["Cashier"], category: "GESTÃO OPERACIONAL", requiresRestaurant: true }
    ];
  }

  const home = homeForUser(user);
  const homeItem: NavigationItem = {
    id: "inicio",
    label: user.role === "Chef" || user.role === "Waiter" || user.role === "Cashier" ? "Início" : "Dashboard",
    icon: "dashboard",
    route: home,
    roles: [role],
    category: "VISÃO GERAL"
  };

  return [homeItem, ...navigationItems.filter((item) =>
    item.route !== home &&
    (item.navigationRoles ?? item.roles).includes(role) &&
    canAccessRoute(user, item.route)
  )];
}
