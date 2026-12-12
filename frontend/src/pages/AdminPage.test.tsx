import { act } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { clearSession, saveSession } from '../lib/auth/session';
import { AdminPage } from './AdminPage';

// React 19's act() needs the test environment flag when there is no test renderer.
(globalThis as { IS_REACT_ACT_ENVIRONMENT?: boolean }).IS_REACT_ACT_ENVIRONMENT = true;

function jsonResponse(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

function problemResponse(body: unknown, status: number) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/problem+json' },
  });
}

async function flush(): Promise<void> {
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0));
    await Promise.resolve();
  });
}

function signIn(roles: string[]) {
  saveSession({
    accessToken: 'phase8-test-token',
    expiresAtUtc: new Date(Date.now() + 60 * 60 * 1000).toISOString(),
    user: {
      userId: '44444444-4444-4444-4444-444444444444',
      email: 'admin@techwise.test',
      displayName: 'Admin Eight',
      roles,
    },
  });
}

interface Call {
  url: string;
  method: string;
  body: unknown;
}

const targetUser = {
  userId: '55555555-5555-5555-5555-555555555555',
  email: 'shopper@techwise.test',
  displayName: 'Shopper Five',
  accountStatusCode: 'Active',
  roles: ['Customer'],
};

const adminUser = {
  userId: '44444444-4444-4444-4444-444444444444',
  email: 'admin@techwise.test',
  displayName: 'Admin Eight',
  accountStatusCode: 'Active',
  roles: ['Administrator'],
};

const auditEntry = {
  action: 'admin.role.grant',
  actorUserId: adminUser.userId,
  targetId: targetUser.userId,
  outcome: 'Succeeded',
  eventAt: '2026-12-09T12:00:00.000Z',
  metadataJson: '{"roleCode":"Reviewer"}',
};

async function renderAdmin(stub: (call: Call) => Response | null) {
  const calls: Call[] = [];

  vi.stubGlobal(
    'fetch',
    vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const call: Call = {
        url: String(input),
        method: init?.method ?? 'GET',
        body: init?.body ? JSON.parse(String(init.body)) : null,
      };
      calls.push(call);

      const response = stub(call);

      if (!response) {
        throw new Error(`Unexpected request in AdminPage test: ${call.method} ${call.url}`);
      }

      return response;
    }),
  );

  const container = document.createElement('div');
  document.body.appendChild(container);
  const root: Root = createRoot(container);

  await act(async () => {
    root.render(
      <MemoryRouter initialEntries={['/admin']}>
        <AdminPage />
      </MemoryRouter>,
    );
  });
  await flush();
  await flush();

  return {
    container,
    calls,
    cleanup: async () => {
      await act(async () => {
        root.unmount();
      });
      container.remove();
    },
  };
}

function listStub(users: unknown[]) {
  return (call: Call): Response | null => {
    if (call.url.startsWith('/api/v1/admin/users')) {
      return jsonResponse(users);
    }

    if (call.url.startsWith('/api/v1/admin/audit/role-changes')) {
      return jsonResponse([auditEntry]);
    }

    return null;
  };
}

afterEach(() => {
  vi.unstubAllGlobals();
  clearSession();
  document.body.innerHTML = '';
});

describe('AdminPage access control', () => {
  it('asks a signed-out visitor to sign in and makes no request', async () => {
    const { container, calls, cleanup } = await renderAdmin(() => null);

    expect(container.textContent).toContain('Sign in to open the administrator console');
    expect(calls.length).toBe(0);

    await cleanup();
  });

  it('hides role management from a customer and never calls the admin API', async () => {
    signIn(['Customer']);

    const { container, calls, cleanup } = await renderAdmin(() => null);

    expect(container.textContent).toContain('Administrator access required');
    expect(calls.length).toBe(0);

    await cleanup();
  });
});

describe('AdminPage role management', () => {
  it('lists accounts and grants a role through the API, then shows the audit trail', async () => {
    signIn(['Administrator']);
    let granted = false;

    const { container, calls, cleanup } = await renderAdmin((call) => {
      if (call.url === `/api/v1/admin/users/${targetUser.userId}/roles` && call.method === 'POST') {
        granted = true;
        return jsonResponse({ ...targetUser, roles: ['Customer', 'Reviewer'] });
      }

      return listStub([granted ? { ...targetUser, roles: ['Customer', 'Reviewer'] } : targetUser])(call);
    });

    expect(container.textContent).toContain('shopper@techwise.test');
    expect(container.textContent).toContain('Granted Reviewer');
    expect(container.textContent).toContain(auditEntry.actorUserId);

    const grant = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Grant Reviewer'),
    );
    expect(grant).not.toBeNull();

    await act(async () => {
      grant!.click();
    });
    await flush();
    await flush();
    await flush();

    const post = calls.find((call) => call.method === 'POST');
    expect(post).toBeDefined();
    expect(post!.body).toEqual({ roleCode: 'Reviewer' });
    expect(container.textContent).toContain('Granted Reviewer for shopper@techwise.test.');
    expect(container.textContent).toContain('Revoke Reviewer');

    await cleanup();
  });

  it('surfaces the server refusal when the last Administrator cannot be revoked', async () => {
    signIn(['Administrator']);

    const { container, calls, cleanup } = await renderAdmin((call) => {
      if (call.url === `/api/v1/admin/users/${adminUser.userId}/roles/Administrator` && call.method === 'DELETE') {
        return problemResponse(
          {
            type: 'urn:techwise:problem:last_administrator',
            title: 'The request conflicts with the current state of the resource.',
            status: 409,
            detail: 'The last Administrator cannot be removed.',
            code: 'last_administrator',
          },
          409,
        );
      }

      return listStub([adminUser])(call);
    });

    const revoke = Array.from(container.querySelectorAll('button')).find((button) =>
      button.textContent?.includes('Revoke Administrator'),
    );
    expect(revoke).not.toBeNull();

    await act(async () => {
      revoke!.click();
    });
    await flush();
    await flush();

    const deletion = calls.find((call) => call.method === 'DELETE');
    expect(deletion).toBeDefined();
    expect(deletion!.url).toBe(`/api/v1/admin/users/${adminUser.userId}/roles/Administrator`);
    expect(container.textContent).toContain('The last Administrator cannot be removed.');

    await cleanup();
  });
});
