
import api from "../../api/api";

const branchService = {
  async getAll() {
    const response = await api.get("/admin/branches");
    return response.data;
  },

  async getById(branchId) {
    const response = await api.get(`/admin/branches/${branchId}`);
    return response.data;
  },

  async create(branchData) {
    const response = await api.post("/admin/branches", branchData);
    return response.data;
  },

  async update(branchId, branchData) {
    const response = await api.put(
      `/admin/branches/${branchId}`,
      branchData
    );
    return response.data;
  },

  async updateStatus(branchId, isActive) {
    const response = await api.patch(
      `/admin/branches/${branchId}/status`,
      { isActive }
    );
    return response.data;
  },
};

export default branchService;
