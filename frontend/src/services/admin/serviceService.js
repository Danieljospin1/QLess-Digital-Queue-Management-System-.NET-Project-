
import api from "../../api/api";

const serviceService = {
  async getAll() {
    const response = await api.get("/admin/services");
    return response.data;
  },

  async getById(serviceId) {
    const response = await api.get(`/admin/services/${serviceId}`);
    return response.data;
  },

  async create(serviceData) {
    const response = await api.post("/admin/services", serviceData);
    return response.data;
  },

  async update(serviceId, serviceData) {
    const response = await api.put(
      `/admin/services/${serviceId}`,
      serviceData
    );
    return response.data;
  },

  async updateStatus(serviceId, isActive) {
    const response = await api.patch(
      `/admin/services/${serviceId}/status`,
      { isActive }
    );
    return response.data;
  },

  async delete(serviceId) {
    const response = await api.delete(`/admin/services/${serviceId}`);
    return response.data;
  },
};

export default serviceService;
