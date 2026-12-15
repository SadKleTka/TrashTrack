namespace DomainModel.Models.Model.Geo;

/// <summary>
/// Где находится точка по данным 2ГИС
/// </summary>
/// <param name="District">Район города: «Октябрьский»</param>
/// <param name="LivingArea">Жилмассив или микрорайон: «Кок-Жар», «жилмассив Ак-Орго», «6 микрорайон»</param>
/// <param name="Street">Улица: «улица Осмонкула»</param>
public record PlaceArea(string? District, string? LivingArea, string? Street);
