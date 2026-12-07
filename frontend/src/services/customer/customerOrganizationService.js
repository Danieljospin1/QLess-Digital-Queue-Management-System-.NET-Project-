
import api from "../../api/api";

const customerOrganizationService = {
  async getOrganizations() {
    const response = await api.get("/organizations");
    return response.data;
  },

  async getBranches(organizationId) {
    const response = await api.get(
      `/organizations/${organizationId}/branches`
    );
    return response.data;
  },

  async getBranchServices(organizationId, branchId) {
    const response = await api.get(
      `/organizations/${organizationId}/branches/${branchId}/services`
    );
    return response.data;
  },
};

export default customerOrganizationService;
