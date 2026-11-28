import { apiClientWithAuth } from "~/services/api/client";

export type AvailableIntegrationId = "telegram" | "ifood" | "planilhas";

export interface IntegrationSettingsDto {
  telegramEnabled: boolean;
  ifoodEnabled: boolean;
  spreadsheetImportEnabled: boolean;
}

type IntegrationSettingsResponse = Omit<IntegrationSettingsDto, "ifoodEnabled"> & {
  ifoodEnabled?: boolean;
  iFoodEnabled?: boolean;
};

const normalizeSettings = (settings: IntegrationSettingsResponse): IntegrationSettingsDto => ({
  telegramEnabled: settings.telegramEnabled,
  ifoodEnabled: settings.ifoodEnabled ?? settings.iFoodEnabled ?? false,
  spreadsheetImportEnabled: settings.spreadsheetImportEnabled
});

const mine = "/api/me/restaurant/integrations";

export const integrationSettingsService = {
  async getMine() {
    return normalizeSettings(await apiClientWithAuth<IntegrationSettingsResponse>(mine));
  },
  async getRestaurant(restaurantId: number) {
    return normalizeSettings(await apiClientWithAuth<IntegrationSettingsResponse>(`/api/restaurants/${restaurantId}/integrations`));
  },
  async setMine(id: AvailableIntegrationId, enabled: boolean) {
    return normalizeSettings(await apiClientWithAuth<IntegrationSettingsResponse>(`${mine}/${id}`, { method: "PUT", body: { enabled } }));
  },
  async setRestaurant(restaurantId: number, id: AvailableIntegrationId, enabled: boolean) {
    return normalizeSettings(await apiClientWithAuth<IntegrationSettingsResponse>(`/api/restaurants/${restaurantId}/integrations/${id}`, { method: "PUT", body: { enabled } }));
  },
};
