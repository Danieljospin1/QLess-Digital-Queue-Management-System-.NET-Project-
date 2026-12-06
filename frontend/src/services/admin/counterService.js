
import api from "../../api/api";

const counterService = {
  async getAll() {
    const response = await api.get("/admin/counters");
    return response.data;
  },

  async getById(counterId) {
    const response = await api.get(`/admin/counters/${counterId}`);
    return response.data;
  },

  async create(counterData) {
    const response = await api.post("/admin/counters", counterData);
    return response.data;
  },

  async update(counterId, counterData) {
    const response = await api.put(
      `/admin/counters/${counterId}`,
      counterData
    );
    return response.data;
  },

  async updateStatus(counterId, isActive) {
    const response = await api.patch(
      `/admin/counters/${counterId}/status`,
      { isActive }
    );
    return response.data;
  },

  async delete(counterId) {
    const response = await api.delete(`/admin/counters/${counterId}`);
    return response.data;
  },
};

export default counterService;
