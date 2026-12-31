Feature: Ordinary Background

  # Without the hashtag it stays as it is
  Background:
    Given the till is opened

  Scenario Outline: The Background runs for each scenario
    Then the till was opened in this scenario

    Examples:
      | row |
      | 1   |
      | 2   |
      | 3   |
