import os
import mysql.connector

conn = mysql.connector.connect(host="localhost", user="root", password=os.environ.get("MYSQL_PWD", ""))
cursor = conn.cursor()

for db in ["ace_shard", "ace_world"]:
    cursor.execute(f"SHOW TABLES IN {db}")
    tables = [row[0] for row in cursor.fetchall()]
    for t in tables:
        cursor.execute(f"DESCRIBE {db}.{t}")
        cols = cursor.fetchall()
        for col in cols:
            col_name = col[0]
            col_type = col[1]
            if "int" in col_type:
                try:
                    cursor.execute(f"SELECT COUNT(*) FROM {db}.{t} WHERE `{col_name}` = 2248278445")
                    cnt = cursor.fetchone()[0]
                    if cnt > 0:
                        print(f"MATCH: {db}.{t}.{col_name} has {cnt} rows with 2248278445 (0x860201AD)")
                    cursor.execute(f"SELECT COUNT(*) FROM {db}.{t} WHERE `{col_name}` >> 16 = 0x8602")
                    cnt2 = cursor.fetchone()[0]
                    if cnt2 > 0:
                        print(f"MATCH (0x8602xxxx): {db}.{t}.{col_name} has {cnt2} rows")
                except Exception as e:
                    pass
conn.close()

