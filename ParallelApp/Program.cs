using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

class Program
{
    const int LAB_NUMBER = 9;
    const string LAB_TITLE = "Паралельна обробка матриць (аналог OpenMP schedule)";
    const string GROUP = "302-ТК";
    const string STUDENT = "Кутейко Роман Олегович";
    const int VARIANT = 5;
    const int TASK_NO = 1;

    static void Main(string[] args)
    {
        int n = 6; // розмір матриць і кількість потоків
        Random rnd = new Random();

        // -----------------------------
        // SINGLE/MASTER — вивід інформації
        // -----------------------------
        Console.WriteLine("=== single/master ===");
        Console.WriteLine($"Лабораторна: {LAB_NUMBER}");
        Console.WriteLine($"Назва: {LAB_TITLE}");
        Console.WriteLine($"Група: {GROUP}");
        Console.WriteLine($"Студент: {STUDENT}");
        Console.WriteLine($"Варіант: {VARIANT}, Завдання: {TASK_NO}");
        Console.WriteLine($"Розмір матриць: {n} x {n}");
        Console.WriteLine();

        // -----------------------------
        // Створення матриць A та B
        // -----------------------------
        int[,] A = new int[n, n];
        int[,] B = new int[n, n];

        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                A[i, j] = rnd.Next(0, 10);
                B[i, j] = rnd.Next(0, 10);
            }

        PrintMatrix("A", A, n);
        PrintMatrix("B", B, n);

        // -----------------------------
        // Обробка A — schedule(static, chunk=1)
        // -----------------------------
        Console.WriteLine("\n=== Обробка A: schedule(static, chunk=1) ===");
        var resultA = ProcessMatrix(A, n, ScheduleType.Static, chunk: 1, ComputeRowA);
        PrintResult(resultA, n);

        // -----------------------------
        // Обробка B — schedule(dynamic, chunk=2)
        // -----------------------------
        Console.WriteLine("\n=== Обробка B: schedule(dynamic, chunk=2) ===");
        var resultB = ProcessMatrix(B, n, ScheduleType.Dynamic, chunk: 2, ComputeRowB);
        PrintResult(resultB, n);

        // -----------------------------
        // Індивідуальне завдання: нулі
        // -----------------------------
        Console.WriteLine("\n=== Індивідуальне завдання: кількість нульових елементів ===");
        var zerosA = CountZeros(A, n);
        var zerosB = CountZeros(B, n);

        for (int i = 0; i < n; i++)
            Console.WriteLine($"Рядок {i}: A -> {zerosA[i]} нулів, B -> {zerosB[i]} нулів");
    }

    // Типи schedule
    enum ScheduleType { Static, Dynamic, Guided }

    // Структура результату
    struct ScheduleResult
    {
        public long[] Values;
        public int[] ThreadPerRow;
        public Dictionary<int, List<int>> RowsPerThread;
    }

    // -------------------------------------------------------
    // Обробка матриці з різними типами schedule
    // -------------------------------------------------------
    static ScheduleResult ProcessMatrix(
        int[,] M,
        int n,
        ScheduleType type,
        int chunk,
        Func<int[], int, long> computeFn)
    {
        var result = new long[n];
        var threadUsed = new int[n];
        var rowAssignments = GenerateSchedule(n, Environment.ProcessorCount, type, chunk);

        Parallel.ForEach(rowAssignments, pair =>
        {
            int threadId = Environment.CurrentManagedThreadId;
            foreach (var row in pair.Value)
            {
                int[] rowData = GetRow(M, row);
                long val = computeFn(rowData, row);
                result[row] = val;
                threadUsed[row] = threadId;
            }
        });

        // Збираємо статистику
        var rowsPerThread = new Dictionary<int, List<int>>();
        for (int i = 0; i < n; i++)
        {
            if (!rowsPerThread.ContainsKey(threadUsed[i]))
                rowsPerThread[threadUsed[i]] = new List<int>();
            rowsPerThread[threadUsed[i]].Add(i);
        }

        return new ScheduleResult
        {
            Values = result,
            ThreadPerRow = threadUsed,
            RowsPerThread = rowsPerThread
        };
    }

    // -------------------------------------------------------
    // Генерація розподілу рядків (імітація OpenMP schedule)
    // -------------------------------------------------------
    static Dictionary<int, List<int>> GenerateSchedule(int nRows, int nThreads, ScheduleType type, int chunk)
    {
        var result = new Dictionary<int, List<int>>();
        for (int i = 0; i < nThreads; i++)
            result[i] = new List<int>();

        List<List<int>> blocks = new();

        // формуємо блоки розміром chunk
        for (int i = 0; i < nRows; i += chunk)
        {
            List<int> block = new();
            for (int j = i; j < Math.Min(i + chunk, nRows); j++)
                block.Add(j);
            blocks.Add(block);
        }

        if (type == ScheduleType.Static)
        {
            for (int i = 0; i < blocks.Count; i++)
                result[i % nThreads].AddRange(blocks[i]);
        }
        else if (type == ScheduleType.Dynamic)
        {
            int t = 0;
            foreach (var block in blocks)
            {
                result[t % nThreads].AddRange(block);
                t++;
            }
        }
        else if (type == ScheduleType.Guided)
        {
            int remaining = nRows;
            int index = 0;
            int pos = 0;
            while (pos < nRows)
            {
                int size = Math.Max(chunk, (int)Math.Ceiling((double)remaining / nThreads));
                List<int> block = new();
                for (int j = pos; j < Math.Min(pos + size, nRows); j++)
                    block.Add(j);

                result[index % nThreads].AddRange(block);

                pos += size;
                remaining = nRows - pos;
                index++;
            }
        }

        return result;
    }

    // -------------------------------------------------------
    // Функції обчислення рядків
    // -------------------------------------------------------
    static long ComputeRowA(int[] row, int i)
    {
        long s = 0;
        for (int j = 0; j < row.Length; j++)
            s += row[j] * (long)Math.Pow(j + 1, i + 1);
        return s;
    }

    static long ComputeRowB(int[] row, int i)
    {
        long s = 0;
        for (int j = 0; j < row.Length; j++)
            s += (long)Math.Pow(row[j], (j % 3) + 1);
        return s;
    }

    // -------------------------------------------------------
    // Підрахунок нулів
    // -------------------------------------------------------
    static int[] CountZeros(int[,] M, int n)
    {
        int[] res = new int[n];
        for (int i = 0; i < n; i++)
        {
            int cnt = 0;
            for (int j = 0; j < n; j++)
                if (M[i, j] == 0) cnt++;
            res[i] = cnt;
        }
        return res;
    }

    // -------------------------------------------------------
    // Допоміжні функції
    // -------------------------------------------------------
    static int[] GetRow(int[,] M, int row)
    {
        int n = M.GetLength(1);
        int[] arr = new int[n];
        for (int j = 0; j < n; j++)
            arr[j] = M[row, j];
        return arr;
    }

    static void PrintMatrix(string name, int[,] M, int n)
    {
        Console.WriteLine($"Матриця {name}:");
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
                Console.Write(M[i, j] + " ");
            Console.WriteLine();
        }
        Console.WriteLine();
    }

    static void PrintResult(ScheduleResult res, int n)
    {
        Console.WriteLine("Результати обробки:");
        for (int i = 0; i < n; i++)
            Console.WriteLine($"row {i}: {res.Values[i]} (thread {res.ThreadPerRow[i]})");

        Console.WriteLine("\nРозподіл рядків по потоках:");
        foreach (var p in res.RowsPerThread)
            Console.WriteLine($"thread {p.Key}: rows [{string.Join(", ", p.Value)}]");
    }
}
