import {
  useCallback,
  useEffect,
  useMemo,
  useState,
  type FormEvent,
  type MouseEvent,
  type ReactNode,
} from "react";
import "./App.css";
import { accessToken, useAuth } from "./auth";

const API = import.meta.env.VITE_API_URL ?? "http://localhost:5080/api";
type Entity = {
  id: number;
  createdBy: string;
  updatedAt: string;
  version: number;
  [key: string]: unknown;
};
type Resource = Entity & {
  sku: string;
  name: string;
  type: string;
  description?: string;
  unit: string;
  quantity: number;
  reorderLevel: number;
  costPrice: number;
  unitPrice: number;
  currency: string;
  trackInventory: boolean;
  isActive: boolean;
};
type Customer = Entity & {
  customerNumber: string;
  name: string;
  email?: string;
  phone?: string;
  address?: string;
  shippingAddress?: string;
  taxNumber?: string;
  currency: string;
  isActive: boolean;
};
type Counterparty = Entity & {
  counterpartyNumber: string;
  name: string;
  type: string;
  contactPerson?: string;
  email?: string;
  phone?: string;
  address?: string;
  taxNumber?: string;
  isActive: boolean;
};
type OrderItem = {
  resourceId: number;
  resource?: Resource;
  quantity: number;
  unitPrice: number;
  discountPercent?: number;
  taxPercent?: number;
  lineTotal?: number;
};
type Order = Entity & {
  number: string;
  orderDate: string;
  dueDate?: string;
  status: string;
  customerId: number;
  customer?: Customer;
  counterpartyId?: number;
  counterparty?: Counterparty;
  currency: string;
  notes?: string;
  total: number;
  items: OrderItem[];
};

async function request<T>(path: string, options?: RequestInit): Promise<T> {
  const token = await accessToken();
  const response = await fetch(`${API}${path}`, {
    ...options,
    headers: {
      "Content-Type": "application/json",
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
  });
  if (!response.ok) {
    const body = await response.json().catch(() => ({}));
    throw new Error(body.message ?? `Request failed (${response.status})`);
  }
  return response.status === 204 ? (undefined as T) : response.json();
}
const money = (value: number) =>
  new Intl.NumberFormat("en-US", { style: "currency", currency: "EUR" }).format(
    value,
  );

function NavLink({
  to,
  className,
  children,
}: {
  to: string;
  className?: string | ((state: { isActive: boolean }) => string);
  children: ReactNode;
}) {
  const active = window.location.pathname === to;
  const css =
    typeof className === "function"
      ? className({ isActive: active })
      : className;
  function follow(event: MouseEvent<HTMLAnchorElement>) {
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey)
      return;
    event.preventDefault();
    history.pushState({}, "", to);
    window.dispatchEvent(new PopStateEvent("popstate"));
  }
  return (
    <a href={to} className={css} onClick={follow}>
      {children}
    </a>
  );
}

function Layout({ children }: { children: ReactNode }) {
  const auth = useAuth();
  const links = [
    ["/dashboard", "speedometer2", "Overview"],
    ["/resources", "boxes", "Resources"],
    ["/orders", "receipt", "Orders"],
    ["/customers", "people", "Customers"],
    ["/counterparties", "building", "Counterparties"],
  ];
  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">
          <span className="brand-mark">R</span>
          <div>
            ResourceFlow<small>OPERATIONS</small>
          </div>
        </div>
        <nav>
          {links.map(([to, icon, label]) => (
            <NavLink
              key={to}
              to={to}
              className={({ isActive }) => (isActive ? "active" : "")}
            >
              <i className={`bi bi-${icon}`} />
              {label}
            </NavLink>
          ))}
        </nav>
        <button
          className="sidebar-footer"
          onClick={auth.logout}
          title="Sign out"
        >
          <span className="avatar">
            {auth.username.slice(0, 2).toUpperCase()}
          </span>
          <div>
            <strong>{auth.username}</strong>
            <small>
              {auth.isAdmin ? "Administrator" : "Operations user"} · Sign out
            </small>
          </div>
        </button>
      </aside>
      <main>
        <header>
          <div>
            <span className="eyebrow">OPERATIONS CENTER</span>
            <h1>Resource management</h1>
          </div>
          <span className="live">
            <i /> Secure session
          </span>
        </header>
        <div className="content">{children}</div>
      </main>
    </div>
  );
}
function Title({
  title,
  subtitle,
  action,
}: {
  title: string;
  subtitle: string;
  action?: ReactNode;
}) {
  return (
    <div className="page-title">
      <div>
        <h2>{title}</h2>
        <p>{subtitle}</p>
      </div>
      {action}
    </div>
  );
}
function Loading() {
  return (
    <div className="loading">
      <span className="spinner-border" /> Loading data…
    </div>
  );
}
function ErrorBox({ message }: { message: string }) {
  return (
    <div className="alert alert-danger">
      <i className="bi bi-exclamation-triangle me-2" />
      {message}
    </div>
  );
}

function Dashboard() {
  const [data, setData] = useState<any>();
  useEffect(() => {
    request("/dashboard").then(setData);
  }, []);
  if (!data) return <Loading />;
  const cards = [
    ["boxes", "Resources", data.resources, "Tracked items"],
    ["exclamation-triangle", "Low stock", data.lowStock, "Needs attention"],
    ["people", "Customers", data.customers, "Active accounts"],
    [
      "receipt",
      "Open orders",
      data.openOrders,
      money(data.orderValue) + " pipeline",
    ],
  ];
  return (
    <>
      <Title
        title="Good morning"
        subtitle="Here’s what’s happening across your operations today."
      />
      <div className="metric-grid">
        {cards.map(([icon, label, value, note]) => (
          <div className="metric-card" key={label}>
            <div className="metric-icon">
              <i className={`bi bi-${icon}`} />
            </div>
            <div>
              <span>{label}</span>
              <strong>{value}</strong>
              <small>{note}</small>
            </div>
          </div>
        ))}
      </div>
      <div className="row g-4 mt-1">
        <div className="col-lg-8">
          <div className="panel hero-panel">
            <span className="eyebrow">QUICK START</span>
            <h3>Keep every order moving.</h3>
            <p>
              Create an order, assign resources, then confirm it to reserve
              inventory automatically.
            </p>
            <NavLink className="btn btn-light" to="/orders">
              Manage orders <i className="bi bi-arrow-right ms-2" />
            </NavLink>
          </div>
        </div>
        <div className="col-lg-4">
          <div className="panel h-100">
            <h3>Workspace</h3>
            <div className="summary-row">
              <span>Counterparties</span>
              <strong>{data.counterparties}</strong>
            </div>
            <div className="summary-row">
              <span>Stock health</span>
              <strong>
                {data.resources - data.lowStock}/{data.resources}
              </strong>
            </div>
            <p className="text-secondary small mt-3 mb-0">
              Inventory is reserved only when an order is confirmed.
            </p>
          </div>
        </div>
      </div>
    </>
  );
}

const resourceFields = [
  ["sku", "SKU", "text"],
  ["name", "Resource name", "text"],
  ["type", "Type", "select"],
  ["description", "Description", "text"],
  ["category", "Category", "text"],
  ["unit", "Unit", "text"],
  ["quantity", "Opening quantity", "number"],
  ["reorderLevel", "Reorder level", "number"],
  ["costPrice", "Cost price", "number"],
  ["unitPrice", "Sales price", "number"],
  ["currency", "Currency", "text"],
  ["trackInventory", "Track inventory", "checkbox"],
];
const customerFields = [
  ["customerNumber", "Customer number", "text"],
  ["name", "Legal name", "text"],
  ["tradingName", "Trading name", "text"],
  ["contactPerson", "Contact person", "text"],
  ["email", "Email", "email"],
  ["phone", "Phone", "text"],
  ["address", "Billing address", "text"],
  ["shippingAddress", "Shipping address", "text"],
  ["taxNumber", "Tax number", "text"],
  ["currency", "Currency", "text"],
  ["paymentTerms", "Payment terms", "text"],
  ["creditLimit", "Credit limit", "number"],
];
const counterFields = [
  ["counterpartyNumber", "Counterparty number", "text"],
  ["name", "Company name", "text"],
  ["type", "Type", "select"],
  ["contactPerson", "Contact person", "text"],
  ["email", "Email", "email"],
  ["phone", "Phone", "text"],
  ["address", "Address", "text"],
  ["taxNumber", "Tax number", "text"],
  ["paymentTerms", "Payment terms", "text"],
];

function CrudPage({
  kind,
}: {
  kind: "resources" | "customers" | "counterparties";
}) {
  const auth = useAuth();
  const meta = {
    resources: {
      title: "Resources",
      sub: "Track materials, products and available stock.",
      fields: resourceFields,
      blank: {
        sku: "",
        name: "",
        type: "Goods",
        description: "",
        category: "",
        unit: "pcs",
        quantity: 0,
        reorderLevel: 0,
        costPrice: 0,
        unitPrice: 0,
        currency: "EUR",
        trackInventory: true,
        isActive: true,
      },
    },
    customers: {
      title: "Customers",
      sub: "Manage customer accounts and contact details.",
      fields: customerFields,
      blank: {
        customerNumber: "",
        name: "",
        tradingName: "",
        contactPerson: "",
        email: "",
        phone: "",
        address: "",
        shippingAddress: "",
        taxNumber: "",
        currency: "EUR",
        paymentTerms: "",
        creditLimit: null,
        isActive: true,
      },
    },
    counterparties: {
      title: "Counterparties",
      sub: "Suppliers, carriers and business partners.",
      fields: counterFields,
      blank: {
        counterpartyNumber: "",
        name: "",
        type: "Supplier",
        contactPerson: "",
        email: "",
        phone: "",
        address: "",
        taxNumber: "",
        paymentTerms: "",
        isActive: true,
      },
    },
  }[kind];
  const [items, setItems] = useState<Entity[]>([]),
    [editing, setEditing] = useState<any>(),
    [error, setError] = useState(""),
    [search, setSearch] = useState("");
  const load = useCallback(
    () =>
      request<Entity[]>(`/${kind}`)
        .then(setItems)
        .catch((e) => setError(e.message)),
    [kind],
  );
  useEffect(() => {
    load();
  }, [load]);
  const filtered = items.filter((x) =>
    JSON.stringify(x).toLowerCase().includes(search.toLowerCase()),
  );
  async function save(e: FormEvent) {
    e.preventDefault();
    try {
      await request(`/${kind}${editing.id ? "/" + editing.id : ""}`, {
        method: editing.id ? "PUT" : "POST",
        body: JSON.stringify(editing),
      });
      setEditing(undefined);
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }
  async function remove(id: number) {
    if (!confirm("Delete this record?")) return;
    try {
      await request(`/${kind}/${id}`, { method: "DELETE" });
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }
  return (
    <>
      <Title
        title={meta.title}
        subtitle={meta.sub}
        action={
          auth.isAdmin ? (
            <button
              className="btn btn-primary"
              onClick={() => setEditing({ ...meta.blank })}
            >
              <i className="bi bi-plus-lg me-2" />
              Add{" "}
              {kind === "resources"
                ? "resource"
                : kind === "customers"
                  ? "customer"
                  : "counterparty"}
            </button>
          ) : undefined
        }
      />
      {error && <ErrorBox message={error} />}
      <div className="panel">
        <div className="toolbar">
          <div className="search">
            <i className="bi bi-search" />
            <input
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder={`Search ${kind}...`}
            />
          </div>
          <span>{filtered.length} records</span>
        </div>
        <div className="table-responsive">
          <table className="table align-middle">
            <thead>
              <tr>
                {kind === "resources" ? (
                  <>
                    <th>Resource</th>
                    <th>Stock</th>
                    <th>Price</th>
                    <th>Status</th>
                  </>
                ) : (
                  <>
                    <th>{kind === "customers" ? "Customer" : "Company"}</th>
                    <th>Contact</th>
                    <th>{kind === "customers" ? "Tax no." : "Type"}</th>
                    <th>Status</th>
                  </>
                )}
                <th />
              </tr>
            </thead>
            <tbody>
              {filtered.map((item: any) => (
                <tr key={item.id}>
                  {kind === "resources" ? (
                    <>
                      <td>
                        <strong>{item.name}</strong>
                        <small>
                          {item.sku} · {item.description}
                        </small>
                      </td>
                      <td>
                        <strong>
                          {item.trackInventory
                            ? `${item.quantity} ${item.unit}`
                            : "Not tracked"}
                        </strong>
                        <small>
                          {item.trackInventory
                            ? `Reorder at ${item.reorderLevel}`
                            : item.type}
                        </small>
                      </td>
                      <td>{money(item.unitPrice)}</td>
                      <td>
                        <span
                          className={`badge-soft ${item.trackInventory && item.quantity <= item.reorderLevel ? "warning" : "success"}`}
                        >
                          {item.trackInventory &&
                          item.quantity <= item.reorderLevel
                            ? "Low stock"
                            : "Available"}
                        </span>
                      </td>
                    </>
                  ) : (
                    <>
                      <td>
                        <strong>{item.name}</strong>
                        <small>
                          {kind === "customers"
                            ? item.customerNumber
                            : item.counterpartyNumber}{" "}
                          · {item.address || "No address"}
                        </small>
                      </td>
                      <td>
                        {item.email || "—"}
                        <small>{item.phone}</small>
                      </td>
                      <td>
                        {kind === "customers"
                          ? item.taxNumber || "—"
                          : item.type}
                      </td>
                      <td>
                        <span
                          className={`badge-soft ${item.isActive ? "success" : "cancelled"}`}
                        >
                          {item.isActive ? "Active" : "Inactive"}
                        </span>
                      </td>
                    </>
                  )}
                  <td className="actions">
                    {auth.isAdmin && (
                      <>
                        <button onClick={() => setEditing({ ...item })}>
                          <i className="bi bi-pencil" />
                        </button>
                        <button onClick={() => remove(item.id)}>
                          <i className="bi bi-archive" />
                        </button>
                      </>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          {!filtered.length && <div className="empty">No records found.</div>}
        </div>
      </div>
      {editing && (
        <Modal
          title={`${editing.id ? "Edit" : "Add"} ${meta.title.slice(0, -1)}`}
          close={() => setEditing(undefined)}
        >
          <form onSubmit={save}>
            <div className="row g-3">
              {meta.fields.map(([key, label, type]) => (
                <div
                  className={
                    ["description", "address", "shippingAddress"].includes(key)
                      ? "col-12"
                      : "col-md-6"
                  }
                  key={key}
                >
                  {type === "checkbox" ? (
                    <label className="form-check mt-4">
                      <input
                        className="form-check-input"
                        type="checkbox"
                        checked={Boolean(editing[key])}
                        onChange={(e) =>
                          setEditing({ ...editing, [key]: e.target.checked })
                        }
                      />
                      <span className="form-check-label ms-2">{label}</span>
                    </label>
                  ) : (
                    <>
                      <label className="form-label">{label}</label>
                      {type === "select" ? (
                        <select
                          className="form-select"
                          value={editing[key]}
                          onChange={(e) =>
                            setEditing({ ...editing, [key]: e.target.value })
                          }
                        >
                          {kind === "resources" ? (
                            <>
                              <option>Goods</option>
                              <option>Service</option>
                            </>
                          ) : (
                            <>
                              <option>Supplier</option>
                              <option>Carrier</option>
                              <option>Contractor</option>
                              <option>Partner</option>
                            </>
                          )}
                        </select>
                      ) : (
                        <input
                          className="form-control"
                          type={type}
                          step={type === "number" ? "0.01" : undefined}
                          required={[
                            "sku",
                            "name",
                            "unit",
                            "customerNumber",
                            "counterpartyNumber",
                            "currency",
                          ].includes(key)}
                          value={editing[key] ?? ""}
                          onChange={(e) =>
                            setEditing({
                              ...editing,
                              [key]:
                                type === "number"
                                  ? e.target.value === ""
                                    ? null
                                    : Number(e.target.value)
                                  : e.target.value,
                            })
                          }
                        />
                      )}
                    </>
                  )}
                </div>
              ))}
            </div>
            <ModalActions close={() => setEditing(undefined)} />
          </form>
        </Modal>
      )}
    </>
  );
}

function Orders() {
  const auth = useAuth();
  const [orders, setOrders] = useState<Order[]>([]),
    [resources, setResources] = useState<Resource[]>([]),
    [customers, setCustomers] = useState<Customer[]>([]),
    [parties, setParties] = useState<Counterparty[]>([]),
    [editing, setEditing] = useState<any>(),
    [error, setError] = useState("");
  const load = useCallback(
    () =>
      Promise.all([
        request<Order[]>("/orders"),
        request<Resource[]>("/resources"),
        request<Customer[]>("/customers"),
        request<Counterparty[]>("/counterparties"),
      ])
        .then(([o, r, c, p]) => {
          setOrders(o);
          setResources(r);
          setCustomers(c);
          setParties(p);
        })
        .catch((e) => setError(e.message)),
    [],
  );
  useEffect(() => {
    load();
  }, [load]);
  const blank = () => ({
    orderDate: new Date().toISOString().slice(0, 10),
    dueDate: null,
    customerId: customers[0]?.id ?? 0,
    counterpartyId: null,
    notes: "",
    items: [
      {
        resourceId: resources[0]?.id ?? 0,
        quantity: 1,
        unitPrice: resources[0]?.unitPrice ?? 0,
        discountPercent: 0,
        taxPercent: 0,
      },
    ],
  });
  const total = useMemo(
    () =>
      editing?.items?.reduce(
        (s: number, x: OrderItem) => s + x.quantity * x.unitPrice,
        0,
      ) ?? 0,
    [editing],
  );
  function addLine() {
    setEditing({
      ...editing,
      items: [
        ...editing.items,
        {
          resourceId: resources[0]?.id ?? 0,
          quantity: 1,
          unitPrice: resources[0]?.unitPrice ?? 0,
        },
      ],
    });
  }
  function line(i: number, key: string, value: number) {
    const items = [...editing.items];
    items[i] = { ...items[i], [key]: value };
    if (key === "resourceId")
      items[i].unitPrice =
        resources.find((x) => x.id === value)?.unitPrice ?? 0;
    setEditing({ ...editing, items });
  }
  async function save(e: FormEvent) {
    e.preventDefault();
    try {
      await request(`/orders${editing.id ? "/" + editing.id : ""}`, {
        method: editing.id ? "PUT" : "POST",
        body: JSON.stringify(editing),
      });
      setEditing(undefined);
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }
  async function status(id: number, next: string) {
    try {
      await request(`/orders/${id}/status`, {
        method: "PATCH",
        body: JSON.stringify({ status: next }),
      });
      load();
    } catch (e: any) {
      setError(e.message);
    }
  }
  async function remove(id: number) {
    if (confirm("Delete this draft order?")) {
      try {
        await request(`/orders/${id}`, { method: "DELETE" });
        load();
      } catch (e: any) {
        setError(e.message);
      }
    }
  }
  return (
    <>
      <Title
        title="Orders"
        subtitle="Create, confirm and fulfill customer orders."
        action={
          <button
            className="btn btn-primary"
            disabled={!customers.length || !resources.length}
            onClick={() => setEditing(blank())}
          >
            <i className="bi bi-plus-lg me-2" />
            New order
          </button>
        }
      />
      {error && <ErrorBox message={error} />}
      <div className="panel">
        <div className="table-responsive">
          <table className="table align-middle">
            <thead>
              <tr>
                <th>Order</th>
                <th>Customer</th>
                <th>Date</th>
                <th>Status</th>
                <th>Total</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {orders.map((o) => (
                <tr key={o.id}>
                  <td>
                    <strong>{o.number}</strong>
                    <small>
                      {o.items.length} line item
                      {o.items.length !== 1 ? "s" : ""}
                    </small>
                  </td>
                  <td>
                    {o.customer?.name}
                    <small>{o.counterparty?.name}</small>
                  </td>
                  <td>
                    {o.orderDate}
                    <small>{o.dueDate ? "Due " + o.dueDate : ""}</small>
                  </td>
                  <td>
                    <span className={`badge-soft ${o.status.toLowerCase()}`}>
                      {o.status}
                    </span>
                  </td>
                  <td>
                    <strong>{money(o.total)}</strong>
                  </td>
                  <td className="actions">
                    {(auth.isAdmin || o.createdBy === auth.userId) &&
                      o.status === "Draft" && (
                        <>
                          <button
                            title="Edit"
                            onClick={() =>
                              setEditing({
                                ...o,
                                items: o.items.map((x) => ({
                                  resourceId: x.resourceId,
                                  quantity: x.quantity,
                                  unitPrice: x.unitPrice,
                                  discountPercent: x.discountPercent ?? 0,
                                  taxPercent: x.taxPercent ?? 0,
                                })),
                              })
                            }
                          >
                            <i className="bi bi-pencil" />
                          </button>
                          <button
                            title="Confirm"
                            onClick={() => status(o.id, "Confirmed")}
                          >
                            <i className="bi bi-check2-circle" />
                          </button>
                          <button title="Delete" onClick={() => remove(o.id)}>
                            <i className="bi bi-trash" />
                          </button>
                        </>
                      )}
                    {(auth.isAdmin || o.createdBy === auth.userId) &&
                      o.status === "Confirmed" && (
                        <>
                          <button
                            title="Complete"
                            onClick={() => status(o.id, "Completed")}
                          >
                            <i className="bi bi-box-seam" />
                          </button>
                          {auth.isAdmin && (
                            <button
                              title="Cancel"
                              onClick={() => status(o.id, "Cancelled")}
                            >
                              <i className="bi bi-x-circle" />
                            </button>
                          )}
                        </>
                      )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          {!orders.length && (
            <div className="empty">No orders yet. Create your first order.</div>
          )}
        </div>
      </div>
      {editing && (
        <Modal
          wide
          title={editing.id ? `Edit ${editing.number}` : "Create order"}
          close={() => setEditing(undefined)}
        >
          <form onSubmit={save}>
            <div className="row g-3">
              <div className="col-md-6">
                <label className="form-label">Customer</label>
                <select
                  required
                  className="form-select"
                  value={editing.customerId}
                  onChange={(e) =>
                    setEditing({
                      ...editing,
                      customerId: Number(e.target.value),
                    })
                  }
                >
                  {customers.map((x) => (
                    <option key={x.id} value={x.id}>
                      {x.name}
                    </option>
                  ))}
                </select>
              </div>
              <div className="col-md-6">
                <label className="form-label">Counterparty</label>
                <select
                  className="form-select"
                  value={editing.counterpartyId ?? ""}
                  onChange={(e) =>
                    setEditing({
                      ...editing,
                      counterpartyId: e.target.value
                        ? Number(e.target.value)
                        : null,
                    })
                  }
                >
                  <option value="">None</option>
                  {parties.map((x) => (
                    <option key={x.id} value={x.id}>
                      {x.name}
                    </option>
                  ))}
                </select>
              </div>
              <div className="col-md-6">
                <label className="form-label">Order date</label>
                <input
                  required
                  type="date"
                  className="form-control"
                  value={editing.orderDate}
                  onChange={(e) =>
                    setEditing({ ...editing, orderDate: e.target.value })
                  }
                />
              </div>
              <div className="col-md-6">
                <label className="form-label">Due date</label>
                <input
                  type="date"
                  className="form-control"
                  value={editing.dueDate ?? ""}
                  onChange={(e) =>
                    setEditing({ ...editing, dueDate: e.target.value || null })
                  }
                />
              </div>
            </div>
            <div className="items-head">
              <h4>Order items</h4>
              <button
                type="button"
                className="btn btn-sm btn-outline-primary"
                onClick={addLine}
              >
                Add line
              </button>
            </div>
            {editing.items.map((item: OrderItem, i: number) => (
              <div className="order-line" key={i}>
                <select
                  className="form-select"
                  value={item.resourceId}
                  onChange={(e) =>
                    line(i, "resourceId", Number(e.target.value))
                  }
                >
                  {resources.map((x) => (
                    <option key={x.id} value={x.id}>
                      {x.name} ({x.quantity} {x.unit})
                    </option>
                  ))}
                </select>
                <input
                  className="form-control"
                  type="number"
                  min="0.001"
                  step="0.001"
                  value={item.quantity}
                  onChange={(e) => line(i, "quantity", Number(e.target.value))}
                />
                <input
                  className="form-control"
                  type="number"
                  min="0"
                  step="0.01"
                  value={item.unitPrice}
                  onChange={(e) => line(i, "unitPrice", Number(e.target.value))}
                />
                <strong>{money(item.quantity * item.unitPrice)}</strong>
                <button
                  type="button"
                  onClick={() =>
                    setEditing({
                      ...editing,
                      items: editing.items.filter(
                        (_: any, n: number) => n !== i,
                      ),
                    })
                  }
                >
                  <i className="bi bi-x-lg" />
                </button>
              </div>
            ))}
            <div className="order-total">
              <span>Order total</span>
              <strong>{money(total)}</strong>
            </div>
            <div className="mt-3">
              <label className="form-label">Notes</label>
              <textarea
                className="form-control"
                rows={2}
                value={editing.notes ?? ""}
                onChange={(e) =>
                  setEditing({ ...editing, notes: e.target.value })
                }
              />
            </div>
            <ModalActions close={() => setEditing(undefined)} />
          </form>
        </Modal>
      )}
    </>
  );
}

function Modal({
  title,
  close,
  wide,
  children,
}: {
  title: string;
  close: () => void;
  wide?: boolean;
  children: ReactNode;
}) {
  return (
    <div
      className="modal-backdrop-custom"
      onMouseDown={(e) => e.target === e.currentTarget && close()}
    >
      <div className={`modal-card ${wide ? "wide" : ""}`}>
        <div className="modal-title">
          <div>
            <span className="eyebrow">RESOURCEFLOW</span>
            <h3>{title}</h3>
          </div>
          <button onClick={close}>
            <i className="bi bi-x-lg" />
          </button>
        </div>
        {children}
      </div>
    </div>
  );
}
function ModalActions({ close }: { close: () => void }) {
  return (
    <div className="modal-actions">
      <button type="button" className="btn btn-light" onClick={close}>
        Cancel
      </button>
      <button className="btn btn-primary" type="submit">
        Save changes
      </button>
    </div>
  );
}

export default function App() {
  const [path, setPath] = useState(window.location.pathname);
  useEffect(() => {
    const update = () => setPath(window.location.pathname);
    window.addEventListener("popstate", update);
    return () => window.removeEventListener("popstate", update);
  }, []);
  const page =
    path === "/resources" ? (
      <CrudPage kind="resources" />
    ) : path === "/customers" ? (
      <CrudPage kind="customers" />
    ) : path === "/counterparties" ? (
      <CrudPage kind="counterparties" />
    ) : path === "/orders" ? (
      <Orders />
    ) : (
      <Dashboard />
    );
  return <Layout>{page}</Layout>;
}
