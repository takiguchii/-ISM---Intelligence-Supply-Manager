import { apiClientWithAuth } from "~/services/api/client";

export type AvailableIntegrationId = "telegram" | "ifood" | "planilhas";

export interface IntegrationSettingsDto {
  telegramEnabled: boolean;
  ifoodEnabled: boolean;
  spreadsheetImportEnabled: boolean;
}

const mine = "/api/me/restaurant/integrations";

export const integrationSettingsService = {
  getMine: () => apiClientWithAuth<IntegrationSettingsDto>(mine),
  getRestaurant: (restaurantId: number) =>
    apiClientWithAuth<IntegrationSettingsDto>(`/api/restaurants/${restaurantId}/integrations`),
  setMine: (id: AvailableIntegrationId, enabled: boolean) =>
    apiClientWithAuth<IntegrationSettingsDto>(`${mine}/${id}`, { method: "PUT", body: { enabled } }),
  setRestaurant: (restaurantId: number, id: AvailableIntegrationId, enabled: boolean) =>
    apiClientWithAuth<IntegrationSettingsDto>(`/api/restaurants/${restaurantId}/integrations/${id}`, { method: "PUT", body: { enabled } }),
};
