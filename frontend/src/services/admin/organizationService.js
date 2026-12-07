import api from "../../api/api";

const organizationService = {
  async getDetails() {
    const response = await api.get("/admin/organization");
    return response.data;
  },

  async update(details) {
    const response = await api.put("/admin/organization", details);
    return response.data;
  },
};

export default organizationService;
