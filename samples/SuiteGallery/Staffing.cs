// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;

namespace SuiteGallery;

public sealed record Person(int Id, string Name, string City, string Phone);

public sealed record Department(string Name, params Department[] Parts);

/// <summary>What the form of the lookup page is about.</summary>
public sealed class Staffing : BindableObject
{
	static readonly string[] s_first = ["Amira", "Jonas", "Mei", "Lucia", "Tom", "Nadia", "Samuel", "Chloé", "Ravi", "Ingrid"];
	static readonly string[] s_last = ["Haddad", "Berg", "Tanaka", "Romano", "Baker", "Petrova", "Osei", "Martin", "Kapoor", "Dahl", "Silva"];
	static readonly string[] s_cities = ["Berlin", "Lyon", "Osaka", "Rome", "Oslo", "Accra", "Pune"];

	object? _managerId = 7;
	Department? _department;

	public Staffing()
	{
		// As many as in a large company: the list stays fast.
		for (var i = 0; i < 20_000; i++)
			People.Add(new Person(i + 1, $"{s_first[i % s_first.Length]} {s_last[i % s_last.Length]}{(i < 110 ? "" : " " + ((i / 110) + 1))}", s_cities[i % s_cities.Length], (4000 + i).ToString(CultureInfo.InvariantCulture)));
		Team.Add(People[2]);
		Team.Add(People[7]);
		Team.Add(People[12]);
		_department = Departments[0].Parts[1];
	}

	public List<Person> People { get; } = [];

	public ObservableCollection<Person> Team { get; } = [];

	public Department[] Departments { get; } =
	[
		new("Construction", new Department("Bridges"), new Department("Buildings", new Department("Schools"), new Department("Offices"))),
		new("Administration", new Department("Accounting"), new Department("People")),
	];

	public ObservableCollection<string> Labels { get; } = ["urgent", "public", "renovation"];

	public object? ManagerId
	{
		get => _managerId;
		set
		{
			_managerId = value;
			OnPropertyChanged();
		}
	}

	public Department? Department
	{
		get => _department;
		set
		{
			_department = value;
			OnPropertyChanged();
		}
	}

	/// <summary>A server that needs a moment. A search that is no longer wanted is cancelled.</summary>
	public Func<string, CancellationToken, Task<IEnumerable>> FindCustomers { get; } = async (text, cancel) =>
	{
		if (text.Length < 2)
			return Array.Empty<string>();
		await Task.Delay(400, cancel);
		return Enumerable.Range(1, 5000).Select(i => $"{s_cities[i % s_cities.Length]} {s_last[i % s_last.Length]} Ltd. {i}").Where(c => c.Contains(text, StringComparison.CurrentCultureIgnoreCase)).Take(100).ToList();
	};
}
