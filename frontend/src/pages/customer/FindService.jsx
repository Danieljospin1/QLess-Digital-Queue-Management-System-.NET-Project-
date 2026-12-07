
import { useEffect, useMemo, useState } from "react";
import { useNavigate } from "react-router-dom";
import {
  ArrowLeft,
  ArrowRight,
  Building2,
  Check,
  Clock3,
  MapPin,
  Phone,
  Search,
  Store,
  BriefcaseBusiness,
  RefreshCw,
} from "lucide-react";

import customerOrganizationService from "../../services/customer/customerOrganizationService";
import "./FindService.css";

export default function FindService() {
  const navigate = useNavigate();

  const [step, setStep] = useState("organization");

  const [organizations, setOrganizations] = useState([]);
  const [branches, setBranches] = useState([]);
  const [services, setServices] = useState([]);

  const [selectedOrganization, setSelectedOrganization] = useState(null);
  const [selectedBranch, setSelectedBranch] = useState(null);
  const [selectedService, setSelectedService] = useState(null);

  const [searchTerm, setSearchTerm] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    loadOrganizations();
  }, []);

  async function loadOrganizations() {
    try {
      setLoading(true);
      setError("");

      const data =
        await customerOrganizationService.getOrganizations();

      setOrganizations(Array.isArray(data) ? data : []);
    } catch (err) {
      setError(
        err.response?.data?.message ||
          "Unable to load organizations. Please try again."
      );
    } finally {
      setLoading(false);
    }
  }

  async function handleSelectOrganization(organization) {
    try {
      setLoading(true);
      setError("");

      setSelectedOrganization(organization);
      setSelectedBranch(null);
      setSelectedService(null);
      setBranches([]);
      setServices([]);

      const data =
        await customerOrganizationService.getBranches(
          organization.organizationId
        );

      setBranches(Array.isArray(data) ? data : []);
      setStep("branch");
    } catch (err) {
      setError(
        err.response?.data?.message ||
          "Unable to load branches for this organization."
      );
    } finally {
      setLoading(false);
    }
  }

  async function handleSelectBranch(branch) {
    try {
      setLoading(true);
      setError("");

      setSelectedBranch(branch);
      setSelectedService(null);
      setServices([]);

      const data =
        await customerOrganizationService.getBranchServices(
          selectedOrganization.organizationId,
          branch.branchId
        );

      setServices(Array.isArray(data) ? data : []);
      setStep("service");
    } catch (err) {
      setError(
        err.response?.data?.message ||
          "Unable to load services for this branch."
      );
    } finally {
      setLoading(false);
    }
  }

  function handleBack() {
    setError("");

    if (step === "service") {
      setSelectedService(null);
      setStep("branch");
      return;
    }

    if (step === "branch") {
      setSelectedBranch(null);
      setSelectedService(null);
      setStep("organization");
    }
  }

  function handleContinue() {
    if (!selectedOrganization || !selectedBranch || !selectedService) {
      return;
    }

    navigate("/customer/queue-info", {
      state: {
        organization: selectedOrganization,
        branch: selectedBranch,
        service: selectedService,
      },
    });
  }

  const filteredOrganizations = useMemo(() => {
    const term = searchTerm.trim().toLowerCase();

    if (!term) return organizations;

    return organizations.filter((organization) =>
      [
        organization.organizationName,
        organization.address,
      ]
        .filter(Boolean)
        .some((value) => value.toLowerCase().includes(term))
    );
  }, [organizations, searchTerm]);

  const currentStepNumber =
    step === "organization" ? 1 : step === "branch" ? 2 : 3;

  return (
    <div className="find-service-page">
      <div className="find-service-header">
        <div>
          <span className="find-service-eyebrow">
            CUSTOMER SERVICES
          </span>
          <h1>Find a Service</h1>
          <p>
            Find an organization, choose a branch, and select the
            service you need.
          </p>
        </div>
      </div>

      {/* Progress indicator */}
      <div className="find-service-progress">
        {[
          { number: 1, label: "Organization" },
          { number: 2, label: "Branch" },
          { number: 3, label: "Service" },
        ].map((item, index) => (
          <div
            className={`progress-step ${
              currentStepNumber >= item.number ? "active" : ""
            }`}
            key={item.number}
          >
            <div className="progress-step-icon">
              {currentStepNumber > item.number ? (
                <Check size={16} />
              ) : (
                item.number
              )}
            </div>

            <span>{item.label}</span>

            {index < 2 && <div className="progress-step-line" />}
          </div>
        ))}
      </div>

      <div className="find-service-content">
        <div className="find-service-section-heading">
          <div>
            {step !== "organization" && (
              <button
                type="button"
                className="find-service-back"
                onClick={handleBack}
                disabled={loading}
              >
                <ArrowLeft size={17} />
                Back
              </button>
            )}

            <h2>
              {step === "organization" && "Choose an organization"}
              {step === "branch" && "Choose a branch"}
              {step === "service" && "Choose a service"}
            </h2>

            <p>
              {step === "organization" &&
                "Select the organization where you want to receive a service."}

              {step === "branch" &&
                `Select a branch of ${selectedOrganization?.organizationName}.`}

              {step === "service" &&
                `Available services at ${selectedBranch?.branchName}.`}
            </p>
          </div>
        </div>

        {error && (
          <div className="find-service-error">
            <span>{error}</span>
            <button
              type="button"
              onClick={
                step === "organization"
                  ? loadOrganizations
                  : step === "branch"
                    ? () => handleSelectOrganization(selectedOrganization)
                    : () => handleSelectBranch(selectedBranch)
              }
              disabled={loading}
            >
              <RefreshCw size={15} />
              Retry
            </button>
          </div>
        )}

        {loading ? (
          <div className="find-service-loading">
            <div className="find-service-spinner" />
            <p>Loading {step === "organization" ? "organizations" : step === "branch" ? "branches" : "services"}...</p>
          </div>
        ) : (
          <>
            {step === "organization" && (
              <>
                <div className="organization-search">
                  <Search size={19} />
                  <input
                    type="text"
                    placeholder="Search organizations by name or location..."
                    value={searchTerm}
                    onChange={(event) =>
                      setSearchTerm(event.target.value)
                    }
                  />
                </div>

                {filteredOrganizations.length === 0 ? (
                  <div className="find-service-empty">
                    <Building2 size={35} />
                    <h3>No organizations found</h3>
                    <p>
                      {organizations.length === 0
                        ? "There are currently no organizations available."
                        : "Try searching with a different name or location."}
                    </p>
                  </div>
                ) : (
                  <div className="find-service-grid">
                    {filteredOrganizations.map((organization) => (
                      <button
                        type="button"
                        className="selection-card organization-card"
                        key={organization.organizationId}
                        onClick={() =>
                          handleSelectOrganization(organization)
                        }
                      >
                        <div className="selection-card-icon">
                          <Building2 size={23} />
                        </div>

                        <div className="selection-card-content">
                          <h3>{organization.organizationName}</h3>

                          {organization.address && (
                            <p>
                              <MapPin size={15} />
                              {organization.address}
                            </p>
                          )}

                          {organization.phoneNumber && (
                            <p>
                              <Phone size={14} />
                              {organization.phoneNumber}
                            </p>
                          )}
                        </div>

                        <ArrowRight
                          className="selection-card-arrow"
                          size={19}
                        />
                      </button>
                    ))}
                  </div>
                )}
              </>
            )}

            {step === "branch" && (
              <>
                {branches.length === 0 ? (
                  <div className="find-service-empty">
                    <Store size={35} />
                    <h3>No active branches</h3>
                    <p>
                      This organization currently has no available
                      branches.
                    </p>
                  </div>
                ) : (
                  <div className="find-service-grid">
                    {branches.map((branch) => (
                      <button
                        type="button"
                        className="selection-card"
                        key={branch.branchId}
                        onClick={() => handleSelectBranch(branch)}
                      >
                        <div className="selection-card-icon">
                          <Store size={23} />
                        </div>

                        <div className="selection-card-content">
                          <h3>{branch.branchName}</h3>

                          {branch.address && (
                            <p>
                              <MapPin size={15} />
                              {branch.address}
                            </p>
                          )}

                          {branch.phoneNumber && (
                            <p>
                              <Phone size={14} />
                              {branch.phoneNumber}
                            </p>
                          )}
                        </div>

                        <ArrowRight
                          className="selection-card-arrow"
                          size={19}
                        />
                      </button>
                    ))}
                  </div>
                )}
              </>
            )}

            {step === "service" && (
              <>
                {services.length === 0 ? (
                  <div className="find-service-empty">
                    <BriefcaseBusiness size={35} />
                    <h3>No services available</h3>
                    <p>
                      This branch currently has no active services
                      with available counters.
                    </p>
                  </div>
                ) : (
                  <div className="find-service-grid">
                    {services.map((service) => {
                      const isSelected =
                        selectedService?.serviceId === service.serviceId;

                      return (
                        <button
                          type="button"
                          className={`selection-card service-card ${
                            isSelected ? "selected" : ""
                          }`}
                          key={service.serviceId}
                          onClick={() => setSelectedService(service)}
                        >
                          <div className="selection-card-icon">
                            <BriefcaseBusiness size={23} />
                          </div>

                          <div className="selection-card-content">
                            <h3>{service.serviceName}</h3>

                            {service.description && (
                              <p className="service-description">
                                {service.description}
                              </p>
                            )}

                            <div className="service-meta">
                              <span>
                                <Clock3 size={14} />
                                {service.estimatedDuration} min estimated
                              </span>

                              <span>
                                <Store size={14} />
                                {service.activeCounterCount}{" "}
                                {service.activeCounterCount === 1
                                  ? "counter"
                                  : "counters"}
                              </span>
                            </div>
                          </div>

                          {isSelected ? (
                            <span className="service-selected-icon">
                              <Check size={17} />
                            </span>
                          ) : (
                            <span className="service-radio" />
                          )}
                        </button>
                      );
                    })}
                  </div>
                )}
              </>
            )}
          </>
        )}

        {step === "service" && services.length > 0 && !loading && (
          <div className="find-service-footer">
            <div>
              <span>Selected service</span>
              <strong>
                {selectedService?.serviceName || "Choose a service"}
              </strong>
            </div>

            <button
              type="button"
              className="find-service-continue"
              disabled={!selectedService}
              onClick={handleContinue}
            >
              Continue
              <ArrowRight size={18} />
            </button>
          </div>
        )}
      </div>
    </div>
  );
}
