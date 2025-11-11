import sql from 'mssql';
import { env } from '../config/env.js';

let pool: sql.ConnectionPool | null = null;

const config: sql.config = {
  user: env.MSSQL_USER,
  password: env.MSSQL_PASSWORD,
  server: env.MSSQL_SERVER,
  database: env.MSSQL_DATABASE,
  options: {
    encrypt: env.MSSQL_ENCRYPT,
    trustServerCertificate: env.MSSQL_TRUST_CERT
  }
};

if (env.MSSQL_PORT) {
  config.port = env.MSSQL_PORT;
}

if (env.MSSQL_INSTANCE) {
  config.options = {
    ...config.options,
    instanceName: env.MSSQL_INSTANCE
  };
}

export const getPool = async () => {
  if (!pool) {
    pool = await sql.connect(config);
  }

  if (!pool.connected) {
    await pool.connect();
  }

  return pool;
};

export const closePool = async () => {
  if (pool) {
    await pool.close();
    pool = null;
  }
};

export { sql };

