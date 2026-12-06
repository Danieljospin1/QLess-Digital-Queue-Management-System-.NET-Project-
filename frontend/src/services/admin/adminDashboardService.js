
import api from "../../api/api";

const adminDashboardService = {
  async getOverview() {
    const response = await api.get("/admin/dashboard/overview");
    return response.data;
  },
};

export default adminDashboardService;
